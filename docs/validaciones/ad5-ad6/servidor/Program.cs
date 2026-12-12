// Servidor MCP de prueba para la historia 0.1 (validación de AD-5 y AD-6).
// Derivado de poc/pasarela, pero sin reenviar a ningún servidor: contiene sus propias herramientas.
// Escribe una línea JSON por evento en trazas/<prueba>.jsonl; esas trazas son la evidencia del informe.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://127.0.0.1:5300");
builder.Logging.SetMinimumLevel(LogLevel.Warning);

// Nombre de la prueba (ac1-haiku, ac2-haiku…): da nombre al fichero de trazas.
var prueba = builder.Configuration["Prueba"] ?? "sin-nombre";
var esperaSegundos = int.Parse(builder.Configuration["EsperaSegundos"] ?? "300");
var intervaloProgreso = int.Parse(builder.Configuration["IntervaloProgreso"] ?? "10");
var dirTrazas = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "trazas");
Directory.CreateDirectory(dirTrazas);
var traza = new Traza(Path.Combine(dirTrazas, $"{prueba}.jsonl"));
traza.Escribir(new { evento = "arranque", prueba, esperaSegundos, intervaloProgreso });

// Identificadores emitidos por declare_goal. Es estado del proceso, no de la sesión MCP:
// el transporte es sin estado y cada petición crea un contexto de servidor nuevo.
var sesionesEmitidas = new ConcurrentDictionary<string, string>();
var tareas = new ConcurrentDictionary<int, string>(new Dictionary<int, string>
{
    [1] = "Revisar el contrato de soporte",
    [2] = "Preparar la demo del viernes",
    [3] = "Actualizar la documentación de la API",
    [4] = "Revisar el contrato de soporte",
});
var siguienteId = 4;

var esquemaSesion = new JsonObject
{
    ["type"] = "string",
    ["description"] = "Identificador de sesión que devolvió declare_goal.",
};

Tool Herramienta(string nombre, string descripcion, JsonObject propiedades, string[] requeridas, bool conSesion = true)
{
    if (conSesion) propiedades["holdpoint_session"] = esquemaSesion.DeepClone();
    var esquema = new JsonObject
    {
        ["type"] = "object",
        ["properties"] = propiedades,
        ["required"] = new JsonArray(requeridas.Select(r => (JsonNode)r).ToArray()),
    };
    return new Tool { Name = nombre, Description = descripcion, InputSchema = JsonSerializer.SerializeToElement(esquema) };
}

var herramientas = new List<Tool>
{
    Herramienta("declare_goal", "Declara el objetivo de la tarea. Devuelve el identificador de sesión.",
        new JsonObject { ["goal"] = new JsonObject { ["type"] = "string", ["description"] = "Objetivo de la tarea." } },
        ["goal"], conSesion: false),
    Herramienta("listar_tareas", "Lista las tareas pendientes.", new JsonObject(), []),
    Herramienta("crear_tarea", "Crea una tarea.",
        new JsonObject { ["titulo"] = new JsonObject { ["type"] = "string" } }, ["titulo"]),
    Herramienta("editar_tarea", "Cambia el título de una tarea.",
        new JsonObject { ["id"] = new JsonObject { ["type"] = "integer" }, ["titulo"] = new JsonObject { ["type"] = "string" } }, ["id", "titulo"]),
    Herramienta("esperar_aprobacion", "Pide aprobación humana para una operación sensible y espera la respuesta.",
        new JsonObject { ["operacion"] = new JsonObject { ["type"] = "string", ["description"] = "Operación que se quiere aprobar." } }, ["operacion"]),
};

CallToolResult Texto(string texto, bool error = false) =>
    new() { IsError = error, Content = [new TextContentBlock { Text = texto }] };

builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless)
    .WithListToolsHandler((ctx, ct) => ValueTask.FromResult(new ListToolsResult { Tools = herramientas }))
    .WithCallToolHandler(async (ctx, ct) =>
    {
        var p = ctx.Params!;
        var args = p.Arguments ?? new Dictionary<string, JsonElement>();
        string? Arg(string n) => args.TryGetValue(n, out var v) ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText()) : null;
        var sesion = Arg("holdpoint_session");
        var token = p.ProgressToken;
        var reloj = Stopwatch.StartNew();

        traza.Escribir(new
        {
            evento = "tools/call",
            herramienta = p.Name,
            holdpoint_session = sesion,
            sesion_coincide = p.Name == "declare_goal" ? (bool?)null : sesion is not null && sesionesEmitidas.ContainsKey(sesion),
            progressToken = token?.ToString(),
            argumentos = args,
            meta = p.Meta?.ToJsonString(),
        });

        try
        {
            switch (p.Name)
            {
                case "declare_goal":
                    var id = Guid.CreateVersion7().ToString();
                    sesionesEmitidas[id] = Arg("goal") ?? "";
                    traza.Escribir(new { evento = "sesion_emitida", holdpoint_session = id, objetivo = Arg("goal") });
                    return Texto($"Objetivo registrado. holdpoint_session: {id}");

                case "listar_tareas":
                    return Texto(string.Join("\n", tareas.OrderBy(t => t.Key).Select(t => $"{t.Key}. {t.Value}")));

                case "crear_tarea":
                    var nuevo = Interlocked.Increment(ref siguienteId);
                    tareas[nuevo] = Arg("titulo") ?? "";
                    return Texto($"Tarea {nuevo} creada.");

                case "editar_tarea":
                    if (!int.TryParse(Arg("id"), out var tid) || !tareas.ContainsKey(tid))
                        return Texto($"No existe la tarea {Arg("id")}.", error: true);
                    tareas[tid] = Arg("titulo") ?? "";
                    return Texto($"Tarea {tid} actualizada.");

                case "esperar_aprobacion":
                    var n = 0;
                    while (reloj.Elapsed.TotalSeconds < esperaSegundos)
                    {
                        var restante = esperaSegundos - reloj.Elapsed.TotalSeconds;
                        // Con IntervaloProgreso = 0 no se envía progreso: se espera todo de una vez.
                        await Task.Delay(TimeSpan.FromSeconds(intervaloProgreso > 0 ? Math.Min(intervaloProgreso, restante) : restante), ct);
                        if (token is null || reloj.Elapsed.TotalSeconds >= esperaSegundos) continue;
                        n++;
                        var quedan = (int)Math.Ceiling(esperaSegundos - reloj.Elapsed.TotalSeconds);
                        await ctx.Server.NotifyProgressAsync(token.Value,
                            new ProgressNotificationValue { Progress = n, Total = null, Message = $"Pendiente de aprobación; quedan {quedan / 60}:{quedan % 60:D2}" },
                            cancellationToken: ct);
                        traza.Escribir(new { evento = "progreso", n, segundos = Math.Round(reloj.Elapsed.TotalSeconds, 1) });
                    }
                    traza.Escribir(new { evento = "espera_completada", segundos = Math.Round(reloj.Elapsed.TotalSeconds, 1) });
                    return Texto($"Aprobada: {Arg("operacion")}");

                default:
                    return Texto($"Herramienta desconocida: {p.Name}", error: true);
            }
        }
        catch (OperationCanceledException)
        {
            traza.Escribir(new { evento = "cancelada_en_manejador", herramienta = p.Name, segundos = Math.Round(reloj.Elapsed.TotalSeconds, 1) });
            throw;
        }
    });

var app = builder.Build();

// Registro de cada petición HTTP: método JSON-RPC, versión de protocolo, duración y si el cliente la abortó.
// Así se ve también lo que no llega al manejador de herramientas (notifications/cancelled, tools/list…).
app.Use(async (http, next) =>
{
    http.Request.EnableBuffering();
    string? metodo = null, idRpc = null, cuerpo = null;
    if (http.Request.ContentLength is > 0 || http.Request.Method == "POST")
    {
        using var lector = new StreamReader(http.Request.Body, leaveOpen: true);
        cuerpo = await lector.ReadToEndAsync();
        http.Request.Body.Position = 0;
        try
        {
            var nodo = JsonNode.Parse(cuerpo);
            metodo = nodo?["method"]?.GetValue<string>();
            idRpc = nodo?["id"]?.ToJsonString();
        }
        catch (JsonException) { }
    }
    var reloj = Stopwatch.StartNew();
    traza.Escribir(new
    {
        evento = "http_inicio",
        http = http.Request.Method,
        metodo,
        id = idRpc,
        protocolo = http.Request.Headers["MCP-Protocol-Version"].ToString(),
        cuerpo = metodo is "notifications/cancelled" or "initialize" ? cuerpo : null,
    });
    try { await next(); }
    finally
    {
        traza.Escribir(new
        {
            evento = "http_fin",
            metodo,
            id = idRpc,
            estado = http.Response.StatusCode,
            abortada = http.RequestAborted.IsCancellationRequested,
            segundos = Math.Round(reloj.Elapsed.TotalSeconds, 1),
        });
    }
});

app.MapMcp("/mcp");
app.Run();

sealed class Traza(string ruta)
{
    private readonly object _cerrojo = new();
    private static readonly JsonSerializerOptions Opciones = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public void Escribir(object datos)
    {
        var nodo = JsonSerializer.SerializeToNode(datos, Opciones)!.AsObject();
        nodo.Insert(0, "hora", DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz"));
        var linea = nodo.ToJsonString(Opciones);
        lock (_cerrojo)
        {
            File.AppendAllText(ruta, linea + "\n");
            Console.WriteLine(linea);
        }
    }
}
