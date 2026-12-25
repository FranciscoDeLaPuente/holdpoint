using Holdpoint.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Holdpoint.Bff.Controllers.OpenApi;

/// <summary>
/// Los errores son <c>ProblemDetails</c> con <c>code</c> (<see cref="ErrorCode"/>), <c>codeDesc</c> y,
/// cuando falla la conexión con un servidor, <c>reason</c> (<see cref="ConnectionFailureReason"/>) y <c>reasonDesc</c>.
/// </summary>
public sealed class ProblemDetailsSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <inheritdoc />
    public async Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.JsonTypeInfo.Type != typeof(ProblemDetails))
        {
            return;
        }

        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Properties["code"] = await context.GetOrCreateSchemaAsync(typeof(ErrorCode), null, cancellationToken);
        schema.Properties["codeDesc"] = new OpenApiSchema { Type = JsonSchemaType.String };
        schema.Properties["reason"] = await context.GetOrCreateSchemaAsync(typeof(ConnectionFailureReason), null, cancellationToken);
        schema.Properties["reasonDesc"] = new OpenApiSchema { Type = JsonSchemaType.String };

        // Los errores del bff siempre llevan estos cinco campos, sin nulos.
        schema.Properties["type"] = new OpenApiSchema { Type = JsonSchemaType.String };
        schema.Properties["title"] = new OpenApiSchema { Type = JsonSchemaType.String };
        schema.Properties["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int32" };
        schema.Required = new HashSet<string> { "type", "title", "status", "code", "codeDesc" };
    }
}
