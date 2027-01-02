import { ConnectionFailureReason, ErrorCode } from '../domain/enums';
import { t } from './index';

// Motivo de un fallo de conexión; sin `reason` o con uno desconocido es «error inesperado».
function reasonText(reason: number | undefined): string {
  switch (reason) {
    case ConnectionFailureReason.Timeout:
      return t('reason.1');
    case ConnectionFailureReason.ConnectionRefused:
      return t('reason.2');
    case ConnectionFailureReason.DnsFailure:
      return t('reason.3');
    case ConnectionFailureReason.TlsFailure:
      return t('reason.4');
    case ConnectionFailureReason.HttpError:
      return t('reason.5');
    case ConnectionFailureReason.Protocol:
      return t('reason.6');
    case ConnectionFailureReason.UnsupportedVersion:
      return t('reason.8');
    default:
      return t('reason.7');
  }
}

/**
 * Texto de un error de la API según su `code`; sin `code` (o sin texto propio) sale el genérico.
 * @param code - Código de error de Holdpoint, si la respuesta lo traía.
 * @param reason - Motivo del fallo de conexión, para los códigos que lo llevan.
 * @param sentCredential - `false` si se conectó sin credencial: un rechazo significa que el servidor pide una.
 * @param refreshing - `true` si el error es de una relectura: el texto dice que no se ha cambiado nada, no guardado.
 * @returns El texto traducido para mostrar al usuario.
 */
export function errorText(code: number | undefined, reason?: number, sentCredential = true, refreshing = false): string {
  const outcome = t(refreshing ? 'error.nothingChanged' : 'error.nothingSaved');
  switch (code) {
    case ErrorCode.InvalidCredentials:
      return t('error.invalidCredentials');
    case ErrorCode.ServerUnreachable:
      return t('error.serverUnreachable', { reason: reasonText(reason), outcome });
    case ErrorCode.NotAnMcpServer:
      return t('error.notAnMcpServer', { reason: reasonText(reason), outcome });
    case ErrorCode.ServerNameTaken:
      return t('error.serverNameTaken');
    case ErrorCode.ToolConflict:
      return t('error.toolConflict', { outcome });
    case ErrorCode.ToolNotFound:
      return t('error.toolNotFound');
    case ErrorCode.Forbidden:
      return t('error.forbidden');
    case ErrorCode.InvalidRequest:
      return t('error.invalidRequest');
    case ErrorCode.GatewayUnavailable:
      return t('error.gatewayUnavailable', { outcome });
    case ErrorCode.ServerCredentialRejected:
      return t(sentCredential ? 'error.serverCredentialRejected' : 'error.serverCredentialRequired', { outcome });
    default:
      return t('error.generic');
  }
}
