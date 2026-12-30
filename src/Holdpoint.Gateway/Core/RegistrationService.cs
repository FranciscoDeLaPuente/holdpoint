using System.Diagnostics;
using Holdpoint.Domain;
using Holdpoint.Gateway.Adapters;

namespace Holdpoint.Gateway.Core;

/// <summary>Petición de alta de un servidor.</summary>
/// <param name="Name">Nombre del servidor.</param>
/// <param name="Url">URL del servidor MCP.</param>
/// <param name="Credential">Credencial del servidor (Bearer), o <see langword="null"/> si no pide ninguna.</param>
public sealed record RegisterRequest(string? Name, string? Url, string? Credential);

/// <summary>Resultado del alta: el id si fue bien, o el error (con su motivo si es un fallo de conexión).</summary>
/// <param name="Id">Identificador del servidor creado, si fue bien.</param>
/// <param name="Error">Código de error, si falló.</param>
/// <param name="Reason">Motivo del fallo de conexión, si lo hay.</param>
/// <param name="Detail">Detalle para el diagnóstico, si lo hay.</param>
public sealed record RegisterResult(Guid? Id, ErrorCode? Error, ConnectionFailureReason? Reason, string? Detail)
{
    /// <summary>Resultado de un alta correcta.</summary>
    /// <param name="id">Identificador del servidor creado.</param>
    public static RegisterResult Ok(Guid id) => new(id, null, null, null);
    /// <summary>Resultado de un alta fallida.</summary>
    /// <param name="error">Código de error.</param>
    /// <param name="reason">Motivo del fallo de conexión, si lo hay.</param>
    /// <param name="detail">Detalle para el diagnóstico, si lo hay.</param>
    public static RegisterResult Fail(ErrorCode error, ConnectionFailureReason? reason = null, string? detail = null) =>
        new(null, error, reason, detail);
}

/// <summary>Orquesta el alta de un servidor: valida, conecta, clasifica y guarda de forma atómica (AD-10).</summary>
/// <param name="repository">Repositorio de servidores y herramientas.</param>
/// <param name="probe">Sonda que lee las herramientas del servidor MCP.</param>
/// <param name="cipher">Cifrador de la credencial.</param>
/// <param name="connectTimeout">Plazo total de la conexión (<c>HP_GATEWAY_CONNECT_TIMEOUT_SECONDS</c>).</param>
public sealed class RegistrationService(
    ServerRepository repository, IMcpProbe probe, CredentialCipher cipher, TimeSpan connectTimeout)
{
    private const int MaxName = 100;
    private const int MaxUrl = 2048;
    private const int MaxCredential = 4096;

    /// <summary>Da de alta un servidor: nada queda guardado si algo falla.</summary>
    /// <param name="request">Datos del alta.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns>El id del servidor creado o el error que corresponde.</returns>
    public async Task<RegisterResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        // Nombre y URL se recortan antes de validar y de guardar.
        request = request with { Name = request.Name?.Trim(), Url = request.Url?.Trim() };
        if (Validate(request) is { } invalid)
        {
            return invalid;
        }
        var name = request.Name!;
        var url = request.Url!;
        var credential = request.Credential;

        // Se comprueba antes de conectar, para no esperar por un error que ya se conoce.
        if (await repository.ServerNameExistsAsync(name, cancellationToken))
        {
            return RegisterResult.Fail(ErrorCode.ServerNameTaken);
        }

        IReadOnlyList<DiscoveredTool> discovered;
        try
        {
            discovered = await probe.ListToolsAsync(new Uri(url), credential, connectTimeout, cancellationToken);
        }
        catch (ProbeException e)
        {
            return RegisterResult.Fail(e.Code, e.Reason, e.Message);
        }

        // Se comprueba aquí, antes de guardar, el conflicto dentro del propio servidor; el índice único cubre el resto.
        var names = discovered.Select(t => t.Name).ToList();
        if (names.Contains(ToolClassifier.DeclareGoalToolName) || names.Distinct(StringComparer.Ordinal).Count() != names.Count)
        {
            return RegisterResult.Fail(ErrorCode.ToolConflict);
        }

        var tools = discovered.Select(t => new NewTool(
            t.Name, t.Description, t.InputSchemaJson, t.AnnotationsJson,
            (short)ToolClassifier.Classify(t.ReadOnlyHint, t.DestructiveHint))).ToList();
        var id = Guid.CreateVersion7();
        var outcome = await repository.InsertAsync(id, name, url, credential is null ? null : cipher.Encrypt(credential), tools, cancellationToken);
        return outcome switch
        {
            InsertOutcome.Created => RegisterResult.Ok(id),
            InsertOutcome.ServerNameTaken => RegisterResult.Fail(ErrorCode.ServerNameTaken),
            InsertOutcome.ToolConflict => RegisterResult.Fail(ErrorCode.ToolConflict),
            InsertOutcome.InvalidTools => RegisterResult.Fail(
                ErrorCode.NotAnMcpServer, ConnectionFailureReason.Protocol, "the server declares tool data that cannot be stored"),
            _ => throw new UnreachableException($"Unexpected insert outcome: {outcome}"),
        };
    }

    /// <summary>Valida la petición ya recortada; devuelve el error, o <see langword="null"/> si es válida.</summary>
    private static RegisterResult? Validate(RegisterRequest request)
    {
        // PostgreSQL no admite U+0000 en `text`: sin rechazarlo aquí, guardar fallaría con un 500.
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > MaxName || request.Name.Contains('\0'))
        {
            return RegisterResult.Fail(ErrorCode.InvalidRequest, detail: "name is required, up to 100 characters and without null characters");
        }
        Uri? uri = null;
        if (string.IsNullOrWhiteSpace(request.Url) || request.Url.Length > MaxUrl || request.Url.Contains('\0')
            || !Uri.TryCreate(request.Url, UriKind.Absolute, out uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return RegisterResult.Fail(ErrorCode.InvalidRequest, detail: "url is required, absolute (http or https), up to 2048 characters and without null characters");
        }
        if (uri!.UserInfo.Length > 0)
        {
            return RegisterResult.Fail(ErrorCode.InvalidRequest, detail: "url cannot carry a user or password");
        }
        // Es opcional; si viene, ASCII imprimible sin espacio (0x21 a 0x7E): vale como valor de una cabecera Bearer.
        if (request.Credential is { } credential
            && (credential.Length is 0 or > MaxCredential || credential.Any(c => c < 0x21 || c > 0x7E)))
        {
            return RegisterResult.Fail(ErrorCode.InvalidRequest, detail: "credential is optional; if present, 1 to 4096 printable ASCII characters without spaces");
        }
        return null;
    }
}
