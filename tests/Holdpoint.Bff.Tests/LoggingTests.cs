using System.Globalization;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 0.5, AC-12: logs JSON de Serilog a la salida estándar y a un fichero diario con 30 días de retención.</summary>
public class LoggingTests
{
    private static bool IsJsonObject(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [Fact]
    public async Task AC12_un_login_deja_logs_json_en_stdout_y_en_fichero_diario_de_30_dias_sin_cuerpo_ni_contrasena()
    {
        var logDir = Path.Combine(Path.GetTempPath(), "hp-bff-logs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(logDir);

        // Ficheros de días anteriores (uno por día, de hace 1 a hace 40 días) para ver la retención.
        var today = DateTime.Now.Date;
        string FileFor(DateTime day) => Path.Combine(logDir, $"bff-{day.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.json");
        for (var d = 1; d <= 40; d++)
        {
            var day = today.AddDays(-d);
            File.WriteAllText(FileFor(day), "{}\n");
            File.SetLastWriteTime(FileFor(day), day.AddHours(12));
        }

        var stdout = new StringWriter();
        var original = Console.Out;
        Console.SetOut(TextWriter.Synchronized(stdout));
        string password;
        try
        {
            await using var app = new BffFactory(logDirectory: logDir);
            password = app.AllRolesPassword;
            using var client = app.CreateApiClient();
            using var login = await Api.LoginAsync(client, BffFactory.AllRolesUser, password);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }
        finally
        {
            Console.SetOut(original);
        }

        // Salida estándar: líneas JSON.
        var stdoutLines = stdout.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.NotEmpty(stdoutLines);
        Assert.All(stdoutLines, l => Assert.True(IsJsonObject(l), "línea de stdout que no es JSON: " + l));

        // Fichero de hoy: bff-AAAAMMDD.json, con JSON por línea y el login atendido.
        var todayFile = FileFor(today);
        Assert.True(File.Exists(todayFile), "no existe el fichero de log de hoy " + todayFile);
        var fileText = ReadShared(todayFile);
        var fileLines = fileText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.NotEmpty(fileLines);
        Assert.All(fileLines, l => Assert.True(IsJsonObject(l), "línea del fichero que no es JSON: " + l));
        Assert.Contains("/api/auth/login", fileText);

        // Retención de 30 días: no queda nada de hace más de 30 días y se conservan los recientes.
        for (var d = 31; d <= 40; d++)
        {
            Assert.False(File.Exists(FileFor(today.AddDays(-d))), $"sigue el log de hace {d} días");
        }
        for (var d = 1; d <= 29; d++)
        {
            Assert.True(File.Exists(FileFor(today.AddDays(-d))), $"se borró el log de hace {d} días");
        }

        // Ni la contraseña ni el cuerpo de la petición (que la lleva).
        var all = stdout + "\n" + fileText;
        Assert.DoesNotContain(password, all);
        Assert.DoesNotContain("\"password\"", all);     // la clave del cuerpo, tal cual
        Assert.DoesNotContain("\\\"password\\\"", all); // o escapada dentro de un JSON
    }
}
