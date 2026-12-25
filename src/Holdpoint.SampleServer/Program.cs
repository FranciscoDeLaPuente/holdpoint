// Servidor MCP de ejemplo: un gestor de tareas sin estado, con las tareas en memoria.
// Solo atiende peticiones con `Authorization: Bearer <HP_SAMPLE_SERVER_TOKEN>`.
using System.Security.Cryptography;
using System.Text;
using Holdpoint.SampleServer;
using ModelContextProtocol.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var token = builder.Configuration["HP_SAMPLE_SERVER_TOKEN"]?.Trim();
if (string.IsNullOrWhiteSpace(token))
    throw new InvalidOperationException(
        "Falta la variable HP_SAMPLE_SERVER_TOKEN: el servidor de ejemplo no arranca sin token.");
// Se compara el hash y no el texto: así FixedTimeEquals recibe siempre dos longitudes iguales.
var expectedToken = SHA256.HashData(Encoding.UTF8.GetBytes(token));

builder.Services.AddSingleton<TaskStore>();
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless)
    .WithTools<TaskTools>();

var app = builder.Build();

// Filtro Bearer: compara los hashes SHA-256 en tiempo constante.
app.Use(async (context, next) =>
{
    var header = context.Request.Headers.Authorization.ToString();
    const string prefix = "Bearer ";
    var valid = header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(header[prefix.Length..].Trim())), expectedToken);
    if (!valid)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Bearer";
        return;
    }
    await next();
});

app.MapMcp("/mcp");
app.Run();

/// <summary>Punto de entrada del servidor de ejemplo; es parcial para que las pruebas lo arranquen con <c>WebApplicationFactory</c>.</summary>
public partial class Program;
