namespace Holdpoint.Domain;

/// <summary>Rol de un usuario del panel (FR-2). Uso: <c>roles</c> en la API; los usuarios vienen de la configuración. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
public enum Role
{
    /// <summary>Administrador.</summary>
    Admin = 1,
    /// <summary>Responsable que aprueba o rechaza llamadas retenidas.</summary>
    Approver = 2,
    /// <summary>Auditor de sesiones.</summary>
    Auditor = 3,
}
