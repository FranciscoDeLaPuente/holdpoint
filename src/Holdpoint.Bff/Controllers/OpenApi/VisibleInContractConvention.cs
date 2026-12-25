using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Holdpoint.Bff.Controllers.OpenApi;

/// <summary>
/// Sin <c>[ApiController]</c> el explorador de API ignora los controllers: esta convención los hace
/// visibles a todos en el contrato, sin activar el resto del comportamiento de <c>[ApiController]</c>.
/// </summary>
public sealed class VisibleInContractConvention : IControllerModelConvention
{
    /// <inheritdoc />
    public void Apply(ControllerModel controller) => controller.ApiExplorer.IsVisible ??= true;
}
