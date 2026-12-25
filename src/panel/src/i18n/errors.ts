import { ErrorCode } from '../domain/enums';
import { t } from './index';

/**
 * Texto de un error de la API según su `code`; sin `code` (o sin texto propio) sale el genérico.
 * @param code - Código de error de Holdpoint, si la respuesta lo traía.
 * @returns El texto traducido para mostrar al usuario.
 */
export function errorText(code: number | undefined): string {
  switch (code) {
    case ErrorCode.InvalidCredentials:
      return t('error.invalidCredentials');
    default:
      return t('error.generic');
  }
}
