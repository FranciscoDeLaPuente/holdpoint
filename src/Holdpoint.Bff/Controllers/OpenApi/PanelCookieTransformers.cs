using Holdpoint.Bff.Presentation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Holdpoint.Bff.Controllers.OpenApi;

/// <summary>Declara el esquema <c>panelCookie</c> (cookie <c>hp_session</c>) y lo exige en los endpoints que piden sesión.</summary>
public sealed class PanelCookieDocumentTransformer : IOpenApiDocumentTransformer
{
    /// <summary>Nombre del esquema de seguridad en el contrato.</summary>
    public const string SchemeName = "panelCookie";

    /// <inheritdoc />
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        // Sin servidores: el endpoint de Development añadiría el de la petición y el contrato dejaría de ser estable.
        document.Servers = [];
        document.Info.Title = "Holdpoint, API REST del panel";
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = PanelCookie.Name,
            Description = "Cookie de sesión del panel",
        };
        return Task.CompletedTask;
    }
}

/// <summary>Añade <c>panelCookie</c> a las operaciones sin <c>[AllowAnonymous]</c>: la política por defecto protege todo lo demás.</summary>
public sealed class PanelCookieOperationTransformer : IOpenApiOperationTransformer
{
    /// <inheritdoc />
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        // La política por defecto exige sesión en todo; solo [AllowAnonymous] la excluye.
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any())
        {
            return Task.CompletedTask;
        }

        operation.Security ??= [];
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(PanelCookieDocumentTransformer.SchemeName, context.Document)] = [],
        });
        return Task.CompletedTask;
    }
}
