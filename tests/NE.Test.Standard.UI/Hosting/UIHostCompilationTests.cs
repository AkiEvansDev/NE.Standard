using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostCompilationTests
{
    [Fact]
    public async Task RuntimeViewShouldCompileRootTitleFanOutBindings()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/runtime");

        CompiledUIBinding[] bindings = [.. view.Bindings.GetController(RecursivePath.Parse(nameof(UITestController.Title)), out var parameters)];

        Assert.Empty(parameters);
        Assert.Equal(2, bindings.Length);

        Assert.Contains(bindings, binding =>
            binding.Kind == CompiledUIBindingKind.ComponentProperty &&
            binding.Address.Property == TextComponent.TitleProperty &&
            binding.Mode == UIBindingMode.OneWay
        );

        Assert.Contains(bindings, binding =>
            binding.Kind == CompiledUIBindingKind.ComponentProperty &&
            binding.Address.Property == IInputComponent.ValueProperty &&
            binding.Mode == UIBindingMode.TwoWay
        );
    }

    [Fact]
    public async Task RuntimeViewShouldCompileRelativeBindingInsideCurrentItemContext()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/runtime");

        CompiledUIBinding titleBinding = Assert.Single(view.Bindings.All, binding =>
        {
            if (binding.Kind != CompiledUIBindingKind.ComponentProperty)
                return false;

            if (binding.Address.Property != TextComponent.TitleProperty)
                return false;

            CompiledUIBindingSource source = view.Sources.GetRequired(binding.SourceId);
            CompiledUIBindingTemplate template = view.Templates.GetRequired(binding.TemplateId);

            return source.Kind == CompiledUIBindingSourceKind.Controller &&
                   template.Template == $"{nameof(UITestController.CurrentItem)}.{nameof(UITestItem.Title)}";
        });

        Assert.Equal(UIBindingMode.OneWay, titleBinding.Mode);
        Assert.Empty(titleBinding.Parameters);
    }

    [Fact]
    public async Task RuntimeViewShouldCompileItemsCollectionBinding()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/runtime");

        CompiledUIBinding collectionBinding = Assert.Single(view.Bindings.All, binding =>
        {
            if (binding.Kind != CompiledUIBindingKind.ComponentCollection)
                return false;

            CompiledUIBindingSource source = view.Sources.GetRequired(binding.SourceId);
            CompiledUIBindingTemplate template = view.Templates.GetRequired(binding.TemplateId);

            return source.Kind == CompiledUIBindingSourceKind.Controller &&
                   template.Template == nameof(UITestController.Items);
        });

        Assert.Equal(nameof(IBindableItemsComponent.Items), collectionBinding.Address.Property.Name);
        Assert.Equal(UIBindingMode.OneWay, collectionBinding.Mode);
        Assert.Empty(collectionBinding.Parameters);
    }

    [Fact]
    public async Task RuntimeViewShouldCompileItemsTemplateRelativeTitleBinding()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/runtime");

        CompiledUIBinding itemTitleBinding = Assert.Single(view.Bindings.All, binding =>
        {
            if (binding.Kind != CompiledUIBindingKind.ComponentProperty)
                return false;

            if (binding.Address.Property != TextComponent.TitleProperty)
                return false;

            CompiledUIBindingSource source = view.Sources.GetRequired(binding.SourceId);
            CompiledUIBindingTemplate template = view.Templates.GetRequired(binding.TemplateId);

            return source.Kind == CompiledUIBindingSourceKind.Controller &&
                   template.Template == $"{nameof(UITestController.Items)}[].{nameof(UITestItem.Title)}";
        });

        Assert.Equal(UIBindingMode.OneWay, itemTitleBinding.Mode);
        _ = Assert.Single(itemTitleBinding.Parameters);
        _ = Assert.Single(itemTitleBinding.DynamicParameterComponentIds);

        CompiledUIBindingParameter parameter = Assert.Single(itemTitleBinding.Parameters);

        Assert.Equal(CompiledUIBindingParameterKind.Dynamic, parameter.Kind);
    }

    [Fact]
    public async Task RuntimeViewShouldCompileCurrentItemCommandArgument()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/runtime");

        CompiledUIEvent compiledEvent = Assert.Single(view.Events.All, compiledEvent =>
            compiledEvent.Command == nameof(UITestController.SetTitleFromCurrentItem)
        );

        CompiledUIActionArgument argument = Assert.Single(compiledEvent.Arguments);

        Assert.Equal("item", argument.Name);
        Assert.Equal(CompiledUIActionArgumentKind.Binding, argument.Kind);
        _ = Assert.NotNull(argument.SourceId);
        _ = Assert.NotNull(argument.TemplateId);

        CompiledUIBindingSource source = view.Sources.GetRequired(argument.SourceId.Value);
        CompiledUIBindingTemplate template = view.Templates.GetRequired(argument.TemplateId.Value);

        Assert.Equal(CompiledUIBindingSourceKind.Controller, source.Kind);
        Assert.Equal($"{nameof(UITestController.Items)}[]", template.Template);

        _ = Assert.Single(argument.Parameters);
        _ = Assert.Single(argument.DynamicParameterComponentIds);

        CompiledUIBindingParameter parameter = Assert.Single(argument.Parameters);

        Assert.Equal(CompiledUIBindingParameterKind.Dynamic, parameter.Kind);
    }

    [Fact]
    public async Task RuntimeViewShouldIndexEventsByAddressAndId()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/runtime");

        CompiledUIEvent compiledEvent = Assert.Single(view.Events.All, compiledEvent =>
            compiledEvent.Command == nameof(UITestController.Click)
        );

        CompiledUIEvent byId = view.Events.GetRequired(compiledEvent.Id);
        CompiledUIEvent byAddress = view.Events.GetRequired(compiledEvent.Address);

        Assert.Same(compiledEvent, byId);
        Assert.Same(compiledEvent, byAddress);
    }

    [Fact]
    public async Task StaticViewShouldCompileWithoutRuntimeBindingsAndEvents()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/static"),
            UITestData.AnonymousSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.False(resolution.HasController);

        Assert.NotNull(resolution.View);

        Assert.Empty(resolution.View.Bindings.All);
        Assert.Empty(resolution.View.Events.All);
        Assert.NotEmpty(resolution.View.Graph.All);
        Assert.NotEmpty(resolution.View.State.All);
    }

    [Fact]
    public async Task InteractionViewShouldCompilePropertyInteractionIndex()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/interaction");

        CompiledUIInteraction interaction = Assert.Single(
            view.Interactions.All,
            interaction => interaction.SourceKind == UIInteractionSourceKind.Property
        );

        _ = Assert.NotNull(interaction.Source);
        Assert.Null(interaction.SourceEvent);

        Assert.Equal(IInputComponent.ValueProperty, interaction.Source.Value.Property);
        Assert.Equal(IVisualComponent.VisibilityProperty, interaction.Target!.Value.Property);
        Assert.Equal(UIComparisonOperator.Required, interaction.Operator);
        Assert.Null(interaction.Value);
        Assert.Equal(UIVisibility.Visible, interaction.TrueValue);
        Assert.Equal(UIVisibility.Collapsed, interaction.FalseValue);

        CompiledUIInteraction bySource = Assert.Single(view.Interactions.GetBySource(interaction.Source.Value));
        CompiledUIInteraction byTarget = Assert.Single(view.Interactions.GetByTarget(interaction.Target.Value));

        Assert.Same(interaction, bySource);
        Assert.Same(interaction, byTarget);
    }

    /// <summary>The effect vocabulary is open: an add-on's kind needs no registration to be raised from an interaction.</summary>
    [Fact]
    public async Task InteractionShouldCarryAnAddOnsOwnGestureEffect()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/add-on-effect");

        CompiledUIInteraction interaction = Assert.Single(view.Interactions.All);

        Assert.NotNull(interaction.Effect);
        Assert.Equal("acme.confetti", interaction.Effect.Kind);
    }

    /// <summary>An effect needing a round trip is a command in all but name, so no interaction may raise it.</summary>
    /// <summary>The refusal is a compile failure; the host answers it with the default error page, the reason in its message.</summary>
    [Fact]
    public async Task InteractionShouldRefuseAnEffectThatIsNotAClientGesture()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigureErrorHandling(errors => errors.IncludeExceptionDetail = true)
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/refused-effect"),
            UITestData.AuthenticatedSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/error", resolution.Route.Route);

        object? message = null;
        Assert.True(resolution.Navigation.Parameters?.TryGetValue("message", out message));
        Assert.Contains("acme.publish", Assert.IsType<UIErrorDetail>(message).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InteractionViewShouldCompileEventInteractionIndex()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/interaction");

        CompiledUIInteraction interaction = Assert.Single(
            view.Interactions.All,
            interaction => interaction.SourceKind == UIInteractionSourceKind.Event
        );

        Assert.Null(interaction.Source);
        _ = Assert.NotNull(interaction.SourceEvent);

        Assert.Equal(EventNames.BeforeClick, interaction.SourceEvent.Value.EventName);
        Assert.Equal(IVisualComponent.VisibilityProperty, interaction.Target!.Value.Property);
        Assert.Equal(UIComparisonOperator.Required, interaction.Operator);
        Assert.Null(interaction.Value);
        Assert.Equal(UIVisibility.Collapsed, interaction.TrueValue);
        Assert.Null(interaction.FalseValue);

        CompiledUIInteraction bySource = Assert.Single(view.Interactions.GetBySource(interaction.SourceEvent.Value));
        CompiledUIInteraction byTarget = Assert.Single(view.Interactions.GetByTarget(interaction.Target.Value));

        Assert.Same(interaction, bySource);
        Assert.Same(interaction, byTarget);
    }

    [Fact]
    public async Task ItemsViewRulesShouldCompileIntoItemsViewState()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/items-view-rules");

        CompiledUIPropertyValue value = Assert.Single(
            view.State.All.SelectMany(state => state.All),
            value => value.Property == IItemsComponent.ItemsViewProperty
        );

        CompiledUIItemsView itemsView = Assert.IsType<CompiledUIItemsView>(value.Value);

        CompiledUIItemsFilter filter = Assert.Single(itemsView.Filters);

        Assert.Equal(nameof(UITestItem.Title), filter.ItemProperty);
        Assert.Equal(UIComparisonOperator.LikeIgnoreCase, filter.Operator);
        Assert.Equal(IInputComponent.ValueProperty, filter.Source.Source!.Value.Property);
        Assert.Equal(UIComparisonOperator.Required, filter.Source.ActiveOperator);
        Assert.Null(filter.Source.ActiveValue);

        CompiledUIItemsSort sort = Assert.Single(itemsView.Sorts);

        Assert.Equal(nameof(UITestItem.Title), sort.ItemProperty);
        Assert.Equal(UIItemsSortDirection.Ascending, sort.Direction);
        Assert.Equal(0, sort.Priority);
        Assert.Equal(IVisualComponent.VisibilityProperty, sort.Source.Source!.Value.Property);
        Assert.Equal(UIComparisonOperator.Equal, sort.Source.ActiveOperator);
        Assert.Equal(true, sort.Source.ActiveValue);
    }

    [Fact]
    public async Task ItemsViewWithoutRulesShouldCompileNullItemsViewState()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/runtime");

        CompiledUIPropertyValue[] values =
        [
            .. view.State.All
            .SelectMany(state => state.All)
            .Where(value => value.Property == IItemsComponent.ItemsViewProperty)
        ];

        Assert.NotEmpty(values);
        Assert.All(values, value => Assert.Null(value.Value));
    }

    [Fact]
    public async Task StaticTextTitleShouldCompileAsTranslatable()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        CompiledView view = await ResolveCompiledViewAsync(testHost, "/static");

        CompiledUIPropertyValue title = Assert.Single(
            view.State.All.SelectMany(state => state.All),
            value => value.Property == TextComponent.TitleProperty && Equals(value.Value, "Static")
        );

        Assert.True(title.IsTranslatable);
        Assert.False(title.IsBind);
        Assert.Null(title.BindingId);
    }

    [Theory]
    [InlineData(EventNames.BeforeClick)]
    [InlineData(EventNames.AfterClick)]
    [InlineData("before-custom")]
    [InlineData("after-custom")]
    public void LifecycleEventsShouldNotCompileAsServerEvents(string eventName)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
        {
            UITestHostFactory.Create(
                configureApplication: application =>
                    _ = application.Route<UILocalLifecycleEventView, UITestController>(
                        "/local-lifecycle-event",
                        _ => new UILocalLifecycleEventView { EventName = eventName }
                    )
            ).Dispose();
        });

        Assert.Contains("reserved for local interactions", exception.Message, StringComparison.Ordinal);
    }

    private static async Task<CompiledView> ResolveCompiledViewAsync(UITestHost testHost, string route)
    {
        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation(route),
            UITestData.AuthenticatedSession(),
            cancellationToken: TestContext.Current.CancellationToken
        ).ConfigureAwait(true);

        Assert.NotNull(resolution.View);

        return resolution.View;
    }
}
