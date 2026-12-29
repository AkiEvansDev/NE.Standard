using System;
using System.Linq;
using NE.Standard.UI.Generators.RecursiveMembers;
using Xunit;

namespace NE.Test.Standard.UI.Generators.RecursiveMembers;

public sealed class RecursiveMemberGeneratorTests
{
    [Fact]
    public void TrackedMemberShouldGenerateNotifyingSetter()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember]
                public partial string? Title { get; set; }
            }
            """);

        Assert.Contains("public partial string? Title", output.Source, StringComparison.Ordinal);
        Assert.Contains("set => SetRecursiveProperty(ref field, value, __recursiveTitleSegment);", output.Source, StringComparison.Ordinal);
    }

    /// <summary>An init-only identity field must stay reachable by path, or path-based command arguments fail at dispatch.</summary>
    [Fact]
    public void UntrackedMemberShouldStayPathResolvableWithoutGeneratingASetter()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember(false)]
                public string Id { get; init; } = "";
            }
            """);

        Assert.Contains("__recursiveIdSegment", output.Source, StringComparison.Ordinal);
        Assert.Contains("case nameof(Id):", output.Source, StringComparison.Ordinal);
        Assert.Contains("value = this.Id;", output.Source, StringComparison.Ordinal);

        Assert.DoesNotContain("SetRecursiveProperty(ref field, value, __recursiveIdSegment)", output.Source, StringComparison.Ordinal);
    }

    /// <summary>A client value arrives boxed as string/long/double/bool, so any other CLR type needs the coercion fallback.</summary>
    [Fact]
    public void NonPrimitiveMemberShouldFallBackToValueCoercion()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember]
                public partial System.DateOnly Date { get; set; }
            }
            """);

        Assert.Contains(
            "if (value is not global::System.DateOnly __typedValue && !global::NE.Standard.UI.Abstractions.Recursive.RecursiveValueCoercion.TryCoerce(value, out __typedValue))",
            output.Source,
            StringComparison.Ordinal);
    }

    /// <summary>Descent is gated on the runtime type, not the declared one, or a nested path under an interface member breaks.</summary>
    [Fact]
    public void InterfaceTypedMemberShouldGenerateNestedRecursiveDescent()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public interface IContract
            {
                string Text { get; }
            }

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember]
                public partial IContract Contract { get; set; }
            }
            """);

        Assert.Contains(
            "if (this.Contract is global::NE.Standard.UI.Abstractions.Recursive.RecursiveObservable __recursive)\n                    return TryGetNestedValue(__recursive, segments, offset + 1, out value);".ReplaceLineEndings(),
            output.Source.ReplaceLineEndings(),
            StringComparison.Ordinal);

        Assert.Contains("return TrySetNestedValue(__recursive, segments, offset + 1, value);", output.Source, StringComparison.Ordinal);
        Assert.Contains("AttachChild(__recursiveContractSegment,", output.Source, StringComparison.Ordinal);
    }

    /// <summary>A type that provably cannot hold a <c>RecursiveObservable</c> must skip the descent: <c>is</c> would be CS8121.</summary>
    [Fact]
    public void SealedUnrelatedMemberShouldNotGenerateNestedRecursiveDescent()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember]
                public partial string Title { get; set; }
            }
            """);

        Assert.DoesNotContain("TryGetNestedValue(__recursive", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("TrySetNestedValue(__recursive", output.Source, StringComparison.Ordinal);
    }

    /// <summary>A member typed by a type parameter is walked unless its constraints rule a <c>RecursiveObservable</c> out.</summary>
    [Theory]
    [InlineData("where T : RecursiveObservable", true)]
    [InlineData("where T : class", true)]
    [InlineData("", true)]
    [InlineData("where T : struct", false)]
    [InlineData("where T : System.Exception", false)]
    public void TypeParameterMemberShouldBeWalkedUnlessConstrainedOut(string constraint, bool walked)
    {
        GeneratorOutput output = Run($$"""
            #nullable enable
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel<T> : RecursiveObservable
                {{constraint}}
            {
                [RecursiveMember]
                public partial T Child { get; set; } = default!;
            }
            """);

        Assert.Equal(walked, output.Source.Contains("AttachChild(__recursiveChildSegment,", StringComparison.Ordinal));
        Assert.Equal(walked, output.Source.Contains("TrySetNestedValue(__recursive", StringComparison.Ordinal));
        Assert.Empty(output.CompilationErrors);
    }

    /// <summary>A hint name is the type's full name: two files of one name, or two nested types of one name in one file, stay apart.</summary>
    [Fact]
    public void SameNamedTypesGetHintNamesOfTheirOwn()
    {
        GeneratorOutput output = GeneratorTestHarness.Run(
            new RecursiveMemberGenerator(),
            ("Orders/Item.cs", Model("Orders", "Item")),
            ("Catalog/Item.cs", Model("Catalog", "Item")),
            ("Documents.cs", """
                using NE.Standard.UI.Abstractions.Recursive;
                using NE.Standard.UI.Primitives.Annotations;

                namespace Test;

                public partial class Order
                {
                    public partial class Line : RecursiveObservable
                    {
                        [RecursiveMember]
                        public partial string? Title { get; set; }
                    }
                }

                public partial class Invoice
                {
                    public partial class Line : RecursiveObservable
                    {
                        [RecursiveMember]
                        public partial string? Title { get; set; }
                    }
                }
                """));

        Assert.Empty(output.Diagnostics);
        Assert.Equal(["Catalog.Item.RecursiveMembers.g.cs", "Orders.Item.RecursiveMembers.g.cs", "Test.Invoice+Line.RecursiveMembers.g.cs", "Test.Order+Line.RecursiveMembers.g.cs"], output.HintNames.Order(StringComparer.Ordinal));
        Assert.Empty(output.CompilationErrors);
    }

    /// <summary>A containing record is re-declared as one, and constraints are left to the author's declaration, which alone may state them.</summary>
    [Fact]
    public void AMemberInsideARecordAndAConstrainedGenericCompiles()
    {
        GeneratorOutput output = Run("""
            #nullable enable
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial record Outer
            {
                public partial class Inner<T> : RecursiveObservable
                    where T : class?, new()
                {
                    [RecursiveMember]
                    public partial string Title { get; set; } = "";
                }
            }

            public partial record struct Pair
            {
                public partial class Node : RecursiveObservable
                {
                    [RecursiveMember]
                    public partial int Count { get; set; }
                }
            }
            """);

        Assert.Contains("partial record Outer", output.Source, StringComparison.Ordinal);
        Assert.Contains("partial record struct Pair", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("where T", output.Source, StringComparison.Ordinal);
        Assert.Empty(output.CompilationErrors);
    }

    /// <summary>Both halves of a partial property must agree on these, so the generated one carries what the declaration says.</summary>
    [Fact]
    public void TheDeclarationModifiersShouldBeCarried()
    {
        GeneratorOutput output = Run("""
            #nullable enable
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class BaseModel : RecursiveObservable
            {
                [RecursiveMember]
                public virtual partial string Title { get; set; } = "";

                [RecursiveMember]
                public virtual partial int Count { get; set; }

                [RecursiveMember]
                public partial int Size { get; set; }
            }

            public partial class DerivedModel : BaseModel
            {
                [RecursiveMember]
                public sealed override partial string Title { get; set; } = "";

                [RecursiveMember]
                public new partial int Size { get; set; }

                [RecursiveMember]
                public required partial string Name { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("public virtual partial string Title", output.Source, StringComparison.Ordinal);
        Assert.Contains("public sealed override partial string Title", output.Source, StringComparison.Ordinal);
        Assert.Contains("public new partial int Size", output.Source, StringComparison.Ordinal);
        Assert.Contains("public required partial string Name", output.Source, StringComparison.Ordinal);
        Assert.Empty(output.CompilationErrors);
    }

    /// <summary>An unconstrained type parameter may close to a reference type, <c>Nullable&lt;T&gt;</c>, or a non-nullable struct.</summary>
    [Theory]
    [InlineData("", true, true)]
    [InlineData("where T : class?", true, false)]
    [InlineData("where T : class", false, false)]
    [InlineData("where T : struct", false, false)]
    public void TypeParameterNullabilityShouldFollowItsConstraints(string constraint, bool acceptsNull, bool guardsStructDefault)
    {
        GeneratorOutput output = Run($$"""
            #nullable enable
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class Wrapper<T> : RecursiveObservable
                {{constraint}}
            {
                [RecursiveMember]
                public partial T Value { get; set; } = default!;
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Empty(output.CompilationErrors);
        Assert.Equal(acceptsNull, output.Source.Contains("Value = default!;", StringComparison.Ordinal));
        Assert.Equal(guardsStructDefault, output.Source.Contains("if (default(T) is not null)", StringComparison.Ordinal));
    }

    [Fact]
    public void FieldBackedMembersOmitParameterlessConstructorWhileComputedMemberEmitsItAndGuardsBasePropagation()
    {
        GeneratorOutput fieldBacked = Run("""
            #nullable enable
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class Child : RecursiveObservable
            {
                [RecursiveMember]
                public partial int Value { get; set; }
            }

            public partial class FieldBackedOwner : RecursiveObservable
            {
                [RecursiveMember]
                public partial Child Child { get; set; } = new();

                [RecursiveMember(false)]
                public RecursiveCollection<Child> Items { get; } = [];
            }
            """);

        Assert.Empty(fieldBacked.Diagnostics);
        Assert.Empty(fieldBacked.CompilationErrors);
        Assert.DoesNotContain("FieldBackedOwner()", fieldBacked.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("visited is not null", fieldBacked.Source, StringComparison.Ordinal);

        GeneratorOutput computed = Run("""
            #nullable enable
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class Child : RecursiveObservable
            {
                [RecursiveMember]
                public partial int Value { get; set; }
            }

            public partial class ComputedOwner : RecursiveObservable
            {
                private readonly Child _child = new();

                [RecursiveMember(false)]
                public Child Current => _child;
            }
            """);

        Assert.Empty(computed.Diagnostics);
        Assert.Empty(computed.CompilationErrors);
        Assert.Contains("public ComputedOwner()", computed.Source, StringComparison.Ordinal);
        Assert.Contains("if (visited is not null && this.Current is ", computed.Source, StringComparison.Ordinal);

        GeneratorOutput virtualExplicit = Run("""
            #nullable enable
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class Child : RecursiveObservable
            {
                [RecursiveMember]
                public partial int Value { get; set; }
            }

            public partial class VirtualExplicitOwner : RecursiveObservable
            {
                public VirtualExplicitOwner(string name)
                {
                    Name = name;
                }

                public string Name { get; }

                [RecursiveMember]
                public virtual partial Child Current { get; set; } = new();
            }
            """);

        Assert.Empty(virtualExplicit.Diagnostics);
        Assert.Empty(virtualExplicit.CompilationErrors);
        Assert.Contains("AttachChild(__recursiveCurrentSegment, __recursiveChild, null);", virtualExplicit.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void GenericTypeAndUnderscoreNamedTypeGetDistinctHintNames()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class Box<T> : RecursiveObservable
            {
                [RecursiveMember]
                public partial T? Value { get; set; }
            }

            public partial class Box_1 : RecursiveObservable
            {
                [RecursiveMember]
                public partial int Count { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Empty(output.CompilationErrors);
        Assert.Equal(["Test.Box_1.RecursiveMembers.g.cs", "Test.Box`1.RecursiveMembers.g.cs"], output.HintNames.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("", false, true)]
    [InlineData("where T : System.IComparable<T>", false, true)]
    [InlineData("where T : class", true, false)]
    [InlineData("where T : struct", true, false)]
    public void AnnotatedNullableTypeParameterShouldGuardUnconstrainedValueTypes(string constraint, bool assignsDefaultDirectly, bool guardsStructDefault)
    {
        GeneratorOutput output = Run($$"""
            #nullable enable
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class AnnotatedBox<T> : RecursiveObservable
                {{constraint}}
            {
                [RecursiveMember]
                public partial T? Value { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Empty(output.CompilationErrors);
        Assert.Equal(assignsDefaultDirectly, output.Source.Contains("this.Value = default;", StringComparison.Ordinal));
        Assert.Equal(guardsStructDefault, output.Source.Contains("if (default(T) is not null)", StringComparison.Ordinal));
    }

    [Fact]
    public void NestedNullabilityKeywordsParameterCollisionsDynamicAndObservableOverrideCompileCleanly()
    {
        GeneratorOutput output = Run("""
            #nullable enable
            using System.Collections.Generic;
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class @class<@in> : RecursiveObservable
            {
                [RecursiveMember]
                public partial List<string?>? Items { get; set; }

                [RecursiveMember]
                public partial int offset { get; set; }

                [RecursiveMember]
                public partial string? value { get; set; }

                [RecursiveMember]
                public partial int visited { get; set; }

                [RecursiveMember]
                public partial int @event { get; set; }

                [RecursiveMember]
                public partial dynamic? Payload { get; set; }
            }

            public partial class ChildNode : RecursiveObservable
            {
                [RecursiveMember]
                public partial int Count { get; set; }
            }

            public partial class BaseHolder : RecursiveObservable
            {
                [RecursiveMember]
                public virtual partial ChildNode? Current { get; set; }
            }

            public partial class DerivedHolder : BaseHolder
            {
                [RecursiveMember]
                public override partial ChildNode? Current { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Empty(output.CompilationErrors);
        Assert.Contains("partial class @class<@in>", output.Source, StringComparison.Ordinal);
        Assert.Contains("global::System.Collections.Generic.List<string?> __typedValue", output.Source, StringComparison.Ordinal);
        Assert.Contains("this.offset = __typedValue;", output.Source, StringComparison.Ordinal);
        Assert.Contains("this.@event = __typedValue;", output.Source, StringComparison.Ordinal);
    }

    private static string Model(string ns, string name)
        => $$"""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace {{ns}};

            public partial class {{name}} : RecursiveObservable
            {
                [RecursiveMember]
                public partial string? Title { get; set; }
            }
            """;

    private static GeneratorOutput Run(string source)
        => GeneratorTestHarness.Run(new RecursiveMemberGenerator(), source);
}
