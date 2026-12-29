using System;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace NE.Standard.UI.Generators.Infrastructure;

internal static class TypedConstantRenderer
{
    public static string Render(TypedConstant value)
    {
        if (value.IsNull)
            return "null";

        if (value.Kind == TypedConstantKind.Enum)
            return RenderEnumConstant(value);

        // An array constant keeps its elements in Values; reading Value throws.
        if (value.Kind == TypedConstantKind.Array)
            return RenderArrayConstant(value);

        // A type argument holds the symbol; its display name alone would read as a type where a value is expected.
        if (value.Kind == TypedConstantKind.Type)
            return value.Value is ITypeSymbol type ? "typeof(" + type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ")" : "null";

        return value.Value switch
        {
            string text => SymbolDisplay.FormatLiteral(text, quote: true),
            char c => SymbolDisplay.FormatLiteral(c, quote: true),
            bool b => b ? "true" : "false",
            // These four have no literal suffix, and a bare literal passed as object boxes an int the property's type is not.
            byte b8 => "(byte)" + b8.ToString(CultureInfo.InvariantCulture),
            sbyte sb8 => "(sbyte)" + sb8.ToString(CultureInfo.InvariantCulture),
            short s16 => "(short)" + s16.ToString(CultureInfo.InvariantCulture),
            ushort us16 => "(ushort)" + us16.ToString(CultureInfo.InvariantCulture),
            int i32 => i32.ToString(CultureInfo.InvariantCulture),
            uint ui32 => ui32.ToString(CultureInfo.InvariantCulture) + "U",
            long i64 => i64.ToString(CultureInfo.InvariantCulture) + "L",
            ulong ui64 => ui64.ToString(CultureInfo.InvariantCulture) + "UL",
            double d => RenderDouble(d),
            float f => RenderSingle(f),
            decimal m => m.ToString(CultureInfo.InvariantCulture) + "m",
            _ => value.Value?.ToString() ?? "null"
        };
    }

    // The non-finite values have no literal; "NaNd" would not compile.
    private static string RenderDouble(double value)
        => double.IsNaN(value) ? "double.NaN"
            : double.IsPositiveInfinity(value) ? "double.PositiveInfinity"
            : double.IsNegativeInfinity(value) ? "double.NegativeInfinity"
            : value.ToString("R", CultureInfo.InvariantCulture) + "d";

    private static string RenderSingle(float value)
        => float.IsNaN(value) ? "float.NaN"
            : float.IsPositiveInfinity(value) ? "float.PositiveInfinity"
            : float.IsNegativeInfinity(value) ? "float.NegativeInfinity"
            : value.ToString("R", CultureInfo.InvariantCulture) + "f";

    private static string RenderArrayConstant(TypedConstant value)
    {
        var elementType = "object?";

        if (value.Type is IArrayTypeSymbol array)
        {
            ITypeSymbol elementSymbol = array.ElementType;

            if (!elementSymbol.IsValueType
                && elementSymbol.NullableAnnotation != NullableAnnotation.Annotated
                && HasNullElement(value))
            {
                elementSymbol = elementSymbol.WithNullableAnnotation(NullableAnnotation.Annotated);
            }

            elementType = elementSymbol.ToGlobalTypeDisplayString();
        }

        var elements = new string[value.Values.Length];

        for (var i = 0; i < elements.Length; i++)
            elements[i] = Render(value.Values[i]);

        return $"new {elementType}[] {{ {string.Join(", ", elements)} }}";
    }

    private static bool HasNullElement(TypedConstant arrayValue)
    {
        foreach (TypedConstant element in arrayValue.Values)
        {
            if (element.IsNull)
                return true;
        }

        return false;
    }

    private static string RenderEnumConstant(TypedConstant value)
    {
        if (value.Type is not INamedTypeSymbol enumType || value.Value is null)
            return "null";

        var enumTypeName = enumType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var rawValue = ToUInt64(value.Value);

        foreach (ISymbol member in enumType.GetMembers())
        {
            if (member is not IFieldSymbol field)
                continue;

            if (!field.HasConstantValue || field.ConstantValue is null)
                continue;

            if (ToUInt64(field.ConstantValue) == rawValue)
                return enumTypeName + "." + CSharpIdentifier.Escape(field.Name);
        }

        return RenderEnumCast(enumTypeName, enumType, value.Value);
    }

    private static ulong ToUInt64(object value)
        => value switch
        {
            byte v => v,
            sbyte v => unchecked((ulong)v),
            short v => unchecked((ulong)v),
            ushort v => v,
            int v => unchecked((ulong)v),
            uint v => v,
            long v => unchecked((ulong)v),
            ulong v => v,
            _ => Convert.ToUInt64(value, CultureInfo.InvariantCulture)
        };

    private static string RenderEnumCast(string enumTypeName, INamedTypeSymbol enumType, object value)
    {
        SpecialType underlyingType = enumType.EnumUnderlyingType?.SpecialType ?? SpecialType.System_Int32;

        // The number in parentheses: "(E)-1" parses as a subtraction.
        return underlyingType is SpecialType.System_Byte or SpecialType.System_UInt16 or SpecialType.System_UInt32 or SpecialType.System_UInt64
            ? "(" + enumTypeName + ")(" + Convert.ToUInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + ")"
            : "(" + enumTypeName + ")(" + Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + ")";
    }
}
