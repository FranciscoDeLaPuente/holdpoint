using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.1 (gateway y BD), AC-2 a AC-8 y AC-16: el alta en la gateway con PostgreSQL 18 real.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegistrationTests(PostgresFixture db)
{
    private static string NewCredential() => "prueba-" + Guid.NewGuid().ToString("N");

    private static void AssertProblem(JsonElement body, int code, int? reason)
    {
        Assert.Equal(code, body.GetProperty("code").GetInt32());
        if (reason is null)
        {
            Assert.False(body.TryGetProperty("reason", out _), "no debería llevar reason");
        }
        else
        {
            Assert.Equal(reason.Value, body.GetProperty("reason").GetInt32());
        }
    }

    [Fact]
    public async Task AC2_url_que_no_responde_en_el_plazo_rechaza_la_conexion_o_no_resuelve_da_422_code_2_con_reason_1_2_o_3_y_no_guarda_nada()
    {
        await db.ResetAsync();
        await using var app = new GatewayFactory(db, connectTimeoutSeconds: 1);
        using var client = app.CreateInternalClient();
        using var silent = new SilentListener();

        var casos = new (Uri Url, int Reason)[]
        {
            (silent.Url, 1),
            (SilentListener.ClosedPortUrl(), 2),
            (new Uri("http://hp-no-existe.invalid/mcp"), 3),
        };
        foreach (var (url, reason) in casos)
        {
            using var response = await GatewayFactory.RegisterAsync(client, "Servidor " + reason, url.ToString(), NewCredential());
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            AssertProblem(await GatewayFactory.JsonAsync(response), 2, reason);
        }

        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task AC3_servidor_que_responde_401_o_403_da_422_code_22_sin_reason_y_no_guarda_nada(int status)
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(behaviour: FakeMcpServer.Behaviour.AlwaysStatus, status: status);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await GatewayFactory.RegisterAsync(client, "Servidor", fake.Url.ToString(), NewCredential());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        AssertProblem(await GatewayFactory.JsonAsync(response), 22, null);
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }

    [Fact]
    public async Task AC4_servidor_que_responde_200_pero_no_habla_mcp_da_422_code_3_con_reason_6_y_no_guarda_nada()
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(behaviour: FakeMcpServer.Behaviour.PlainOk);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await GatewayFactory.RegisterAsync(client, "Servidor", fake.Url.ToString(), NewCredential());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        AssertProblem(await GatewayFactory.JsonAsync(response), 3, 6);
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }

    [Fact]
    public async Task AC5_herramienta_ya_activa_en_otro_servidor_o_llamada_declare_goal_da_409_code_5_y_no_guarda_nada()
    {
        await db.ResetAsync();
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        // Otro servidor activo ya tiene list_tasks.
        await using var first = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        using var ok = await GatewayFactory.RegisterAsync(client, "Primero", first.Url.ToString(), NewCredential());
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var serversBefore = await db.CountAsync("servers");
        var toolsBefore = await db.CountAsync("tools");

        await using var duplicate = await FakeMcpServer.StartAsync(tools: [new FakeTool("otra"), new FakeTool("list_tasks")]);
        using var conflict = await GatewayFactory.RegisterAsync(client, "Segundo", duplicate.Url.ToString(), NewCredential());
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        AssertProblem(await GatewayFactory.JsonAsync(conflict), 5, null);

        // Un servidor con la herramienta reservada declare_goal.
        await using var reserved = await FakeMcpServer.StartAsync(tools: [new FakeTool("declare_goal")]);
        using var reservedResponse = await GatewayFactory.RegisterAsync(client, "Tercero", reserved.Url.ToString(), NewCredential());
        Assert.Equal(HttpStatusCode.Conflict, reservedResponse.StatusCode);
        AssertProblem(await GatewayFactory.JsonAsync(reservedResponse), 5, null);

        Assert.Equal(serversBefore, await db.CountAsync("servers"));
        Assert.Equal(toolsBefore, await db.CountAsync("tools"));
    }

    [Fact]
    public async Task AC6_nombre_repetido_sin_distinguir_mayusculas_ni_acentos_da_409_code_4()
    {
        await db.ResetAsync();
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        await using var first = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        using var ok = await GatewayFactory.RegisterAsync(client, "Gestor de tareas", first.Url.ToString(), NewCredential());
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        foreach (var name in new[] { "gestor de TAREAS", "Géstor de tareas" })
        {
            await using var other = await FakeMcpServer.StartAsync(tools: [new FakeTool("otra_herramienta")]);
            using var response = await GatewayFactory.RegisterAsync(client, name, other.Url.ToString(), NewCredential());
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            AssertProblem(await GatewayFactory.JsonAsync(response), 4, null);
        }
    }

    [Fact]
    public async Task AC7_la_credencial_se_guarda_cifrada_con_aes_gcm_hp_bff_no_la_lee_y_no_sale_en_la_respuesta_ni_en_los_logs()
    {
        await db.ResetAsync();
        var credential = NewCredential();
        await using var fake = await FakeMcpServer.StartAsync(token: credential, tools: [new FakeTool("list_tasks", ReadOnly: true)]);

        var stdout = new StringWriter();
        var original = Console.Out;
        Console.SetOut(TextWriter.Synchronized(stdout));
        string responseText, credentialKey, logDirectory;
        try
        {
            await using var app = new GatewayFactory(db);
            credentialKey = app.CredentialKey;
            logDirectory = app.LogDirectory;
            using var client = app.CreateInternalClient();
            using var response = await GatewayFactory.RegisterAsync(client, "Gestor de tareas", fake.Url.ToString(), credential);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            responseText = await response.Content.ReadAsStringAsync();
        }
        finally
        {
            Console.SetOut(original);
        }

        // credential_encrypted = nonce (12) + texto cifrado + etiqueta (16), con clave = SHA-256 de la clave de la gateway.
        byte[] stored;
        await using (var conn = new NpgsqlConnection(db.AdminConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand("SELECT credential_encrypted FROM servers", conn);
            stored = (byte[])(await cmd.ExecuteScalarAsync())!;
        }
        var plain = Encoding.UTF8.GetBytes(credential);
        Assert.Equal(plain.Length + 12 + 16, stored.Length);
        Assert.DoesNotContain(credential, Encoding.Latin1.GetString(stored));
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(credentialKey));
        var decrypted = new byte[plain.Length];
        using (var aes = new AesGcm(key, 16))
        {
            aes.Decrypt(stored.AsSpan(0, 12), stored.AsSpan(12, plain.Length), stored.AsSpan(12 + plain.Length, 16), decrypted);
        }
        Assert.Equal(credential, Encoding.UTF8.GetString(decrypted));

        // hp_bff no puede leer esa columna.
        await using (var bff = new NpgsqlConnection(db.RoleConnectionString("hp_bff", db.BffPassword)))
        {
            await bff.OpenAsync();
            await using var cmd = new NpgsqlCommand("SELECT credential_encrypted FROM servers", bff);
            var ex = await Assert.ThrowsAsync<PostgresException>(async () => await cmd.ExecuteScalarAsync());
            Assert.Equal("42501", ex.SqlState);
        }

        // Ni la respuesta ni los logs la contienen.
        Assert.DoesNotContain(credential, responseText);
        var logs = new StringBuilder(stdout.ToString());
        foreach (var file in Directory.EnumerateFiles(logDirectory))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            logs.Append(new StreamReader(stream).ReadToEnd());
        }
        Assert.DoesNotContain(credential, logs.ToString());
    }

    [Fact]
    public async Task AC8_la_gateway_envia_authorization_bearer_en_todas_las_peticiones_y_registra_un_servidor_que_solo_habla_2024_11_05()
    {
        await db.ResetAsync();
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        // Servidor actual: el Bearer va en todas las peticiones, sea cual sea el método.
        var credential = NewCredential();
        await using var fake = await FakeMcpServer.StartAsync(token: credential, tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        using var response = await GatewayFactory.RegisterAsync(client, "Actual", fake.Url.ToString(), credential);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        List<(string Method, string? Authorization)> requests;
        lock (fake.Requests) requests = [.. fake.Requests];
        Assert.Contains(requests, r => r.Method == "tools/list");
        Assert.All(requests, r => Assert.Equal("Bearer " + credential, r.Authorization));

        // Servidor antiguo, escrito a mano: solo 2024-11-05 con initialize y sin server/discover.
        var oldCredential = NewCredential();
        await using var old = await RawMcpServer.StartAsync((method, _) => method switch
        {
            "initialize" => new RawMcpServer.Reply(Result: new
            {
                protocolVersion = "2024-11-05",
                capabilities = new { tools = new { } },
                serverInfo = new { name = "antiguo", version = "1.0.0" },
            }),
            "tools/list" => new RawMcpServer.Reply(Result: new
            {
                tools = new[] { new { name = "herramienta_antigua", description = "d", inputSchema = new { type = "object" } } },
            }),
            _ => new RawMcpServer.Reply(Error: new { code = -32601, message = "Method not found" }),
        });
        using var oldResponse = await GatewayFactory.RegisterAsync(client, "Antiguo", old.Url.ToString(), oldCredential);
        Assert.Equal(HttpStatusCode.Created, oldResponse.StatusCode);
        List<(string Method, string? Authorization)> oldRequests;
        lock (old.Requests) oldRequests = [.. old.Requests];
        Assert.Contains(oldRequests, r => r.Method == "tools/list");
        Assert.All(oldRequests, r => Assert.Equal("Bearer " + oldCredential, r.Authorization));
    }

    private static bool IsJsonObject(string line)
    {
        try { return JsonDocument.Parse(line).RootElement.ValueKind == JsonValueKind.Object; }
        catch (JsonException) { return false; }
    }

    [Fact]
    public async Task AC16_un_alta_deja_logs_json_en_stdout_y_en_fichero_diario_de_30_dias_sin_cuerpo_ni_credencial()
    {
        await db.ResetAsync();
        var logDir = Path.Combine(Path.GetTempPath(), "hp-gateway-logs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(logDir);

        // Ficheros de días anteriores (uno por día, de hace 1 a hace 40 días) para ver la retención.
        var today = DateTime.Now.Date;
        string FileFor(DateTime day) => Path.Combine(logDir, $"gateway-{day.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.json");
        for (var d = 1; d <= 40; d++)
        {
            var day = today.AddDays(-d);
            File.WriteAllText(FileFor(day), "{}\n");
            File.SetLastWriteTime(FileFor(day), day.AddHours(12));
        }

        var credential = NewCredential();
        await using var fake = await FakeMcpServer.StartAsync(token: credential, tools: [new FakeTool("list_tasks", ReadOnly: true)]);

        var stdout = new StringWriter();
        var original = Console.Out;
        Console.SetOut(TextWriter.Synchronized(stdout));
        try
        {
            await using var app = new GatewayFactory(db, logDirectory: logDir);
            using var client = app.CreateInternalClient();
            using var response = await GatewayFactory.RegisterAsync(client, "Gestor de tareas", fake.Url.ToString(), credential);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }
        finally
        {
            Console.SetOut(original);
        }

        var stdoutLines = stdout.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.NotEmpty(stdoutLines);
        Assert.All(stdoutLines, l => Assert.True(IsJsonObject(l), "línea de stdout que no es JSON: " + l));

        var todayFile = FileFor(today);
        Assert.True(File.Exists(todayFile), "no existe el fichero de log de hoy " + todayFile);
        using var stream = new FileStream(todayFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var fileText = new StreamReader(stream).ReadToEnd();
        var fileLines = fileText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.NotEmpty(fileLines);
        Assert.All(fileLines, l => Assert.True(IsJsonObject(l), "línea del fichero que no es JSON: " + l));
        Assert.Contains("/internal/servers", fileText);

        for (var d = 31; d <= 40; d++)
        {
            Assert.False(File.Exists(FileFor(today.AddDays(-d))), $"sigue el log de hace {d} días");
        }
        for (var d = 1; d <= 29; d++)
        {
            Assert.True(File.Exists(FileFor(today.AddDays(-d))), $"se borró el log de hace {d} días");
        }

        var all = stdout + "\n" + fileText;
        Assert.DoesNotContain(credential, all);
        Assert.DoesNotContain("\"credential\"", all);
        Assert.DoesNotContain("\\\"credential\\\"", all);
    }
}
