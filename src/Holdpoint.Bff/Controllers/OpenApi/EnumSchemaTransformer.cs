using Holdpoint.Domain;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Text.Json.Nodes;

namespace Holdpoint.Bff.Controllers.OpenApi;

/// <summary>
/// Describe cualquier enumerado de Holdpoint.Domain como entero, con sus valores en <c>enum</c> y sus
/// nombres en <c>x-enum-varnames</c> (AD-9). Se lee por reflexión: no hay listas copiadas.
/// </summary>
public sealed class EnumSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <inheritdoc />
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
        if (!type.IsEnum || type.Assembly != typeof(Role).Assembly)
        {
            return Task.CompletedTask;
        }

        schema.Type = JsonSchemaType.Integer;
        schema.Format = null;
        schema.Pattern = null;
        schema.Enum = Enum.GetValues(type)
            .Cast<object>()
            .Select(v => (JsonNode)JsonValue.Create(Convert.ToInt32(v)))
            .ToList();
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        schema.Extensions["x-enum-varnames"] = new JsonNodeExtension(
            new JsonArray(Enum.GetNames(type).Select(n => (JsonNode)JsonValue.Create(n)).ToArray()));
        return Task.CompletedTask;
    }
}
