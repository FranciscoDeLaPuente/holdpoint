using System.Diagnostics;
using System.Security.Cryptography;
using Holdpoint.Domain;
using Holdpoint.Gateway.Adapters;
using Microsoft.Extensions.Logging;

namespace Holdpoint.Gateway.Core;

/// <summary>Resultado de una relectura: lo que cambió, o el error.</summary>
/// <param name="Changes">Lo que cambió, si fue bien.</param>
/// <param name="Failure">El error, si falló.</param>
public sealed record RefreshResult(ToolComparisonResult? Changes, RegisterResult? Failure)
{
    /// <summary>Resultado de una relectura fallida.</summary>
    /// <param name="error">Código de error.</param>
    /// <param name="reason">Motivo del fallo de conexión, si lo hay.</param>
    /// <param name="detail">Detalle para el diagnóstico, si lo hay.</param>
    public static RefreshResult Fail(ErrorCode error, ConnectionFailureReason? reason = null, string? detail = null) =>
        new(null, RegisterResult.Fail(error, reason, detail));
}

/// <summary>Orquesta la relectura de las herramientas de un servidor: lee, compara y guarda, todo o nada.</summary>
/// <param name="repository">Repositorio de servidores y herramientas.</param>
/// <param name="probe">Sonda que lee las herramientas del servidor MCP.</param>
/// <param name="cipher">Cifrador de la credencial.</param>
/// <param name="connectTimeout">Plazo total de la conexión (<c>HP_GATEWAY_CONNECT_TIMEOUT_SECONDS</c>).</param>
/// <param name="logger">Registro; nunca recibe la credencial.</param>
public sealed class RefreshService(
    ServerRepository repository, IMcpProbe probe, CredentialCipher cipher, TimeSpan connectTimeout,
    ILogger<RefreshService> logger)
{
    /// <summary>Vuelve a leer las herramientas de un servidor: con cualquier error no cambia nada.</summary>
    /// <param name="id">Identificador del servidor.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns>Lo que cambió o el error que corresponde.</returns>
    public async Task<RefreshResult> RefreshAsync(Guid id, CancellationToken cancellationToken)
    {
        // El bloqueo se toma antes de conectar: otra relectura espera y se compara con lo que deje esta.
        await using var server = await repository.LockForRefreshAsync(id, cancellationToken);
        if (server is null)
        {
            return RefreshResult.Fail(ErrorCode.ServerNotFound);
        }

        string? credential = null;
        if (server.CredentialEncrypted is { } encrypted)
        {
            try
            {
                credential = cipher.Decrypt(encrypted);
            }
            catch (CryptographicException)
            {
                logger.LogError("Could not decrypt the stored credential of server {ServerId}", id);
                return RefreshResult.Fail(ErrorCode.ServerCredentialRejected);
            }
        }

        IReadOnlyList<DiscoveredTool> discovered;
        try
        {
            discovered = await probe.ListToolsAsync(new Uri(server.Url), credential, connectTimeout, cancellationToken);
        }
        catch (ProbeException e)
        {
            return RefreshResult.Fail(e.Code, e.Reason, e.Message);
        }

        if (DeclaredTools.Classify(discovered) is not { } tools)
        {
            return RefreshResult.Fail(ErrorCode.ToolConflict);
        }

        var (outcome, changes) = await server.SaveAsync(tools, cancellationToken);
        return outcome switch
        {
            InsertOutcome.Created => new RefreshResult(changes, null),
            InsertOutcome.ToolConflict => RefreshResult.Fail(ErrorCode.ToolConflict),
            InsertOutcome.InvalidTools => new RefreshResult(null, RegisterResult.InvalidTools()),
            _ => throw new UnreachableException($"Unexpected save outcome: {outcome}"),
        };
    }
}
