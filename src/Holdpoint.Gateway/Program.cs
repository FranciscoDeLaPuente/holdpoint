using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Holdpoint.Domain;
using Holdpoint.Gateway.Adapters;
using Holdpoint.Gateway.Core;
using Npgsql;
using Serilog;
using Serilog.Formatting.Compact;

// Gateway de Holdpoint. :8080 es el puerto del agente (/mcp, épica 3) y :8090, el interno (/internal/*).
const int PublicPort = 8080;
const int InternalPort = 8090;
const string ServiceKeyHeader = "X-Holdpoint-Service-Key";

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

// Sin estas dos variables la gateway no arranca.
var serviceKey = configuration["HP_SERVICE_KEY"];
var credentialKey = configuration["HP_GATEWAY_CREDENTIAL_KEY"];
if (string.IsNullOrWhiteSpace(serviceKey))
{
    throw new InvalidOperationException("HP_SERVICE_KEY is missing: the gateway does not start without a service key.");
}
if (string.IsNullOrWhiteSpace(credentialKey))
{
    throw new InvalidOperationException("HP_GATEWAY_CREDENTIAL_KEY is missing: the gateway does not start without an encryption key.");
}
var expectedKey = SHA256.HashData(Encoding.UTF8.GetBytes(serviceKey));

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.ListenAnyIP(PublicPort);
    kestrel.ListenAnyIP(InternalPort);
});

// Logs JSON a la salida estándar y a un fichero diario con 30 días de retención.
var logDirectory = configuration["HP_LOG_DIRECTORY"] ?? "/logs";
builder.Host.UseSerilog((_, logger) => logger
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
    .WriteTo.Console(new RenderedCompactJsonFormatter())
    .WriteTo.File(
        new RenderedCompactJsonFormatter(),
        Path.Combine(logDirectory, "gateway-.json"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30));

// Conexión como hp_gateway. POSTGRES_HOST admite «host:puerto».
builder.Services.AddSingleton(SqlCatalog.LoadEmbedded());
builder.Services.AddSingleton(_ => new NpgsqlDataSourceBuilder(new NpgsqlConnectionStringBuilder
{
    Host = configuration["POSTGRES_HOST"] ?? "postgres",
    Database = configuration["POSTGRES_DB"],
    Username = "hp_gateway",
    Password = configuration["HP_GATEWAY_DB_PASSWORD"],
}.ConnectionString).Build());
builder.Services.AddSingleton<ServerRepository>();
builder.Services.AddSingleton(new CredentialCipher(credentialKey));
builder.Services.AddSingleton<IMcpProbe, McpProbe>();
// El alta y la relectura comparten el plazo de conexión.
var connectTimeout = TimeSpan.FromSeconds(
    int.TryParse(configuration["HP_GATEWAY_CONNECT_TIMEOUT_SECONDS"], out var seconds) && seconds > 0 ? seconds : 10);
builder.Services.AddSingleton(sp => new RegistrationService(
    sp.GetRequiredService<ServerRepository>(), sp.GetRequiredService<IMcpProbe>(),
    sp.GetRequiredService<CredentialCipher>(), connectTimeout));
builder.Services.AddSingleton(sp => new RefreshService(
    sp.GetRequiredService<ServerRepository>(), sp.GetRequiredService<IMcpProbe>(),
    sp.GetRequiredService<CredentialCipher>(), connectTimeout, sp.GetRequiredService<ILogger<RefreshService>>()));

var app = builder.Build();

app.UseSerilogRequestLogging();

// /internal/* solo existe en el puerto interno y exige la clave de servicio (comparada en tiempo constante).
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/internal"))
    {
        // Con TestServer no hay puerto local (0), así que esta guarda solo actúa con Kestrel.
        if (context.Connection.LocalPort == PublicPort)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        var provided = context.Request.Headers[ServiceKeyHeader].ToString();
        if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(provided)), expectedKey))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
    }
    await next();
});

// Alta de un servidor: la petición la hace el bff (AD-10) y el cuerpo nunca se registra en los logs.
app.MapPost("/internal/servers", async (HttpContext context, RegistrationService registration) =>
{
    RegisterRequest? body;
    try
    {
        body = await context.Request.ReadFromJsonAsync<RegisterRequest>(context.RequestAborted);
    }
    catch (Exception e) when (e is JsonException or InvalidOperationException)
    {
        // Cuerpo mal formado o Content-Type que no es JSON: petición no válida.
        body = null;
    }
    var result = body is null
        ? RegisterResult.Fail(ErrorCode.InvalidRequest, detail: "The body is not valid JSON")
        : await registration.RegisterAsync(body, context.RequestAborted);

    if (result.Id is { } id)
    {
        return Results.Json(new { id }, statusCode: StatusCodes.Status201Created);
    }
    return Problem(result);
});

// Relectura de las herramientas de un servidor: sin cuerpo.
app.MapPost("/internal/servers/{id:guid}/refresh", async (Guid id, RefreshService refresh, CancellationToken cancellationToken) =>
{
    var result = await refresh.RefreshAsync(id, cancellationToken);
    return result.Changes is { } changes ? Results.Ok(changes) : Problem(result.Failure!);
});

app.Run();

// Traduce el resultado fallido a ProblemDetails con code/codeDesc y, en fallos de conexión, reason/reasonDesc.
static IResult Problem(RegisterResult result)
{
    var code = result.Error!.Value;
    var status = code switch
    {
        ErrorCode.InvalidRequest => StatusCodes.Status400BadRequest,
        ErrorCode.ServerNotFound => StatusCodes.Status404NotFound,
        ErrorCode.ServerNameTaken or ErrorCode.ToolConflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status422UnprocessableEntity,
    };
    var extensions = new Dictionary<string, object?> { ["code"] = (int)code, ["codeDesc"] = SnakeCase(code.ToString()) };
    if (result.Reason is { } reason)
    {
        extensions["reason"] = (int)reason;
        extensions["reasonDesc"] = SnakeCase(reason.ToString());
    }
    return Results.Problem(title: Title(code), detail: result.Detail, statusCode: status, extensions: extensions);
}

static string Title(ErrorCode code) => code switch
{
    ErrorCode.InvalidRequest => "Invalid request",
    ErrorCode.ServerNotFound => "Server not found",
    ErrorCode.ServerNameTaken => "A server with that name already exists",
    ErrorCode.ToolConflict => "Tool name conflict",
    ErrorCode.ServerCredentialRejected => "The server requires a valid credential",
    ErrorCode.NotAnMcpServer => "The server does not speak MCP",
    _ => "Could not connect to the server",
};

// Nombre del miembro en snake_case: ServerNameTaken pasa a server_name_taken.
static string SnakeCase(string name)
{
    var sb = new StringBuilder(name.Length + 4);
    for (var i = 0; i < name.Length; i++)
    {
        if (char.IsUpper(name[i]) && i > 0)
        {
            sb.Append('_');
        }
        sb.Append(char.ToLowerInvariant(name[i]));
    }
    return sb.ToString();
}

/// <summary>Punto de entrada de la gateway; es parcial para que las pruebas con <c>WebApplicationFactory</c> puedan referirla.</summary>
public partial class Program;
