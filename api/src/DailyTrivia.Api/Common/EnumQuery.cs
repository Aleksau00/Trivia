using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace DailyTrivia.Api.Common;

/// <summary>
/// An enum in the query string, written the way JSON writes it ("inReview"). Minimal APIs bind plain enums
/// case-sensitively ("InReview" only), which would not match the names the generated client sends.
/// </summary>
public readonly record struct EnumQuery<TEnum>(TEnum Value)
    where TEnum : struct, Enum
{
    [SuppressMessage(
        "Design",
        "CA1000:Do not declare static members on generic types",
        Justification = "Minimal APIs bind query values through a static TryParse on the parameter type itself.")]
    public static bool TryParse(string? value, out EnumQuery<TEnum> result)
    {
        if (Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
        {
            result = new EnumQuery<TEnum>(parsed);
            return true;
        }

        result = default;
        return false;
    }
}

/// <summary>Documents <see cref="EnumQuery{TEnum}"/> parameters as the enum's camelCase names.</summary>
public static class EnumQuerySchema
{
    public static Task Transform(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(context);
        if (EnumTypeOf(context.JsonTypeInfo.Type) is { } enumType)
        {
            schema.Type = JsonSchemaType.String;
            schema.Format = null;
            schema.Properties?.Clear();
            schema.Required?.Clear();
            schema.Enum = Names(enumType);
        }

        return Task.CompletedTask;
    }

    /// <summary>Single (non-array) query parameters are described without schema transformers, so fix them here.</summary>
    public static Task TransformOperation(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);
        foreach (var description in context.Description.ParameterDescriptions)
        {
            if (EnumTypeOf(description.Type) is { } enumType
                && operation.Parameters?.FirstOrDefault(p => p.Name == description.Name) is OpenApiParameter parameter)
            {
                parameter.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Enum = Names(enumType) };
            }
        }

        return Task.CompletedTask;
    }

    private static Type? EnumTypeOf(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        return underlying.IsGenericType && underlying.GetGenericTypeDefinition() == typeof(EnumQuery<>)
            ? underlying.GetGenericArguments()[0]
            : null;
    }

    private static List<JsonNode> Names(Type enumType) =>
        [.. Enum.GetNames(enumType).Select(name => (JsonNode)JsonValue.Create(JsonNamingPolicy.CamelCase.ConvertName(name)))];
}
