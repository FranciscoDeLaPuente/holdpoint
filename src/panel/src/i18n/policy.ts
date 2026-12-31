import { Policy } from '../domain/enums';
import { t } from '.';

/**
 * Nombre de una política en el idioma de la interfaz.
 * @param policy - Política.
 * @returns El texto traducido.
 */
export function policyText(policy: Policy): string {
  return {
    [Policy.Allow]: t('policy.1'),
    [Policy.Block]: t('policy.2'),
    [Policy.RequireApproval]: t('policy.3'),
  }[policy];
}
