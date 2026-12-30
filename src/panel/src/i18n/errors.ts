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
 * @param sentCredential - `false` si el alta se envió sin credencial: un rechazo significa que el servidor pide una.
 * @returns El texto traducido para mostrar al usuario.
 */
export function errorText(code: number | undefined, reason?: number, sentCredential = true): string {
  switch (code) {
    case ErrorCode.InvalidCredentials:
      return t('error.invalidCredentials');
    case ErrorCode.ServerUnreachable:
      return t('error.serverUnreachable', { reason: reasonText(reason) });
    case ErrorCode.NotAnMcpServer:
      return t('error.notAnMcpServer', { reason: reasonText(reason) });
    case ErrorCode.ServerNameTaken:
      return t('error.serverNameTaken');
    case ErrorCode.ToolConflict:
      return t('error.toolConflict');
    case ErrorCode.InvalidRequest:
      return t('error.invalidRequest');
    case ErrorCode.GatewayUnavailable:
      return t('error.gatewayUnavailable');
    case ErrorCode.ServerCredentialRejected:
      return sentCredential ? t('error.serverCredentialRejected') : t('error.serverCredentialRequired');
    default:
      return t('error.generic');
  }
}
