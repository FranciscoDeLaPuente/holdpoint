using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Holdpoint.Bff.Controllers.OpenApi;

/// <summary>
/// Los textos del contrato son salidas del sistema y van en inglés: salen de <c>[Description]</c> en tipos y propiedades,
/// nunca de los comentarios XML (que van en castellano). Cualquier descripción sin atributo se descarta.
/// También deja los enteros como <c>integer</c>, sin la alternativa <c>string</c> que añade la lectura numérica desde texto.
/// </summary>
public sealed class EnglishSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <inheritdoc />
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var description = context.JsonPropertyInfo is { } property
            ? property.AttributeProvider?.GetCustomAttributes(typeof(DescriptionAttribute), true)
                .OfType<DescriptionAttribute>().FirstOrDefault()?.Description
            : context.JsonTypeInfo.Type.GetCustomAttribute<DescriptionAttribute>()?.Description;
        schema.Description = description;

        var type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
        if (type == typeof(int) || type == typeof(long) || type == typeof(short))
        {
            schema.Type = JsonSchemaType.Integer;
            schema.Pattern = null;
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// Los resúmenes y descripciones de las operaciones salen de <c>[EndpointSummary]</c> y <c>[EndpointDescription]</c>, en inglés;
/// se descartan los de los comentarios XML, las descripciones de parámetros y del cuerpo, y todos los tipos de contenido del cuerpo salvo <c>application/json</c>.
/// </summary>
public sealed class EnglishOperationTransformer : IOpenApiOperationTransformer
{
    /// <inheritdoc />
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        operation.Summary = metadata.OfType<IEndpointSummaryMetadata>().FirstOrDefault()?.Summary;
        operation.Description = metadata.OfType<IEndpointDescriptionMetadata>().FirstOrDefault()?.Description;
        foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
        {
            parameter.Description = null;
        }
        if (operation.RequestBody is OpenApiRequestBody body)
        {
            body.Description = null;
            foreach (var contentType in body.Content?.Keys.Where(k => k != "application/json").ToList() ?? [])
            {
                body.Content!.Remove(contentType);
            }
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// Las propiedades que son una referencia a otro esquema (enumerados) heredan un texto de los comentarios XML, en castellano;
/// se descartan, porque la descripción vive en el esquema referenciado.
/// </summary>
public sealed class EnglishDocumentTransformer : IOpenApiDocumentTransformer
{
    /// <inheritdoc />
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        foreach (var schema in document.Components?.Schemas?.Values ?? [])
        {
            foreach (var property in schema.Properties?.Values ?? [])
            {
                if (property is OpenApiSchemaReference reference)
                {
                    reference.Description = null;
                }
            }
        }
        return Task.CompletedTask;
    }
}
