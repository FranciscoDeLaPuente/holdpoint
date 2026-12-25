using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Holdpoint.Bff.Data;
using Holdpoint.Bff.Presentation;
using Holdpoint.Bff.Services;
using Holdpoint.Bff.Transformers;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;
using Npgsql;
using Serilog;
using Serilog.Formatting.Compact;

// bff del panel (AD-21): acceso con cookie (AD-14), logs de Serilog y claves en PostgreSQL.
var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

// Logs JSON a la salida estándar y a un fichero diario con 30 días de retención.
var logDirectory = configuration["HP_LOG_DIRECTORY"] ?? "/logs";
builder.Host.UseSerilog((_, logger) => logger
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
    .WriteTo.Console(new RenderedCompactJsonFormatter())
    .WriteTo.File(
        new RenderedCompactJsonFormatter(),
        Path.Combine(logDirectory, "bff-.json"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30));

// Conexión como hp_bff. POSTGRES_HOST admite «host:puerto».
builder.Services.AddSingleton(SqlCatalog.LoadEmbedded());
builder.Services.AddSingleton(_ =>
{
    var connection = new NpgsqlConnectionStringBuilder
    {
        Host = configuration["POSTGRES_HOST"] ?? "postgres", // admite «host:puerto»
        Database = configuration["POSTGRES_DB"],
        Username = "hp_bff",
        Password = configuration["HP_BFF_DB_PASSWORD"],
    };
    return new NpgsqlDataSourceBuilder(connection.ConnectionString).Build();
});
builder.Services.AddSingleton<DataProtectionKeyRepository>();

// Todas las instancias comparten las claves, con el mismo nombre de aplicación.
builder.Services.AddDataProtection().SetApplicationName("Holdpoint");
builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
    new ConfigureOptions<KeyManagementOptions>(o => o.XmlRepository = sp.GetRequiredService<DataProtectionKeyRepository>()));

builder.Services.AddSingleton<UserStore>();
builder.Services.AddSingleton<SessionRevocations>();

// Todos los controllers salen en el contrato OpenAPI, sin repetir un atributo en cada uno.
builder.Services.AddControllers(options =>
    options.Conventions.Add(new Holdpoint.Bff.Controllers.OpenApi.VisibleInContractConvention()));

// Contrato OpenAPI (AD-20): sale del código, con enumerados de Domain, errores ProblemDetails y panelCookie.
builder.Services.AddOpenApi(options =>
{
    options.AddSchemaTransformer<Holdpoint.Bff.Controllers.OpenApi.EnumSchemaTransformer>();
    options.AddSchemaTransformer<Holdpoint.Bff.Controllers.OpenApi.ProblemDetailsSchemaTransformer>();
    options.AddDocumentTransformer<Holdpoint.Bff.Controllers.OpenApi.PanelCookieDocumentTransformer>();
    options.AddOperationTransformer<Holdpoint.Bff.Controllers.OpenApi.PanelCookieOperationTransformer>();
});
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = PanelCookie.Name;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = false;

        // Sin sesión, 401 con ProblemDetails; nunca una redirección.
        options.Events.OnRedirectToLogin = context =>
            ProblemFactory.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized,
                ErrorCode.Unauthenticated, "Hace falta iniciar sesión");
        options.Events.OnRedirectToAccessDenied = context =>
            ProblemFactory.WriteAsync(context.HttpContext, StatusCodes.Status403Forbidden,
                ErrorCode.Forbidden, "No tienes permiso");

        // Una sesión cerrada con logout no vale aunque se reenvíe su cookie.
        options.Events.OnValidatePrincipal = async context =>
        {
            var sessionId = context.Principal?.FindFirst(UserTransformer.SessionIdClaim)?.Value;
            var revocations = context.HttpContext.RequestServices.GetRequiredService<SessionRevocations>();
            if (sessionId is null || revocations.IsRevoked(sessionId))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().Build());

var app = builder.Build();

app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi("/openapi/{documentName}.yaml").AllowAnonymous();
}

// Falla al arrancar si un usuario está incompleto o tiene un rol desconocido. Va tras mapear los endpoints
// para que la generación del contrato al compilar (sin HP_USERS) llegue a verlos.
app.Services.GetRequiredService<UserStore>();
app.Run();

/// <summary>Punto de entrada del bff del panel; es parcial para que las pruebas de integración arranquen la aplicación con <c>WebApplicationFactory</c>.</summary>
public partial class Program;
