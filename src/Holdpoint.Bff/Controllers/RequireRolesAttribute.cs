using Holdpoint.Domain;
using Microsoft.AspNetCore.Authorization;

namespace Holdpoint.Bff.Controllers;

/// <summary>Declara los roles que exige un endpoint (FR-2, AD-14): basta con tener uno cualquiera de ellos.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class RequireRolesAttribute : AuthorizeAttribute
{
    /// <summary>Crea el atributo con los roles aceptados.</summary>
    /// <param name="roles">Roles que dan acceso; basta con uno.</param>
    /// <remarks>Los claims de rol llevan el número del enumerado (<c>"1"</c>), y <c>Roles</c> los lee como «cualquiera de ellos».</remarks>
    public RequireRolesAttribute(params Role[] roles) =>
        Roles = string.Join(',', roles.Select(r => ((int)r).ToString(System.Globalization.CultureInfo.InvariantCulture)));
}
