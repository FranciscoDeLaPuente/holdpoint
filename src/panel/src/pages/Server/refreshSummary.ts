import type { RefreshResult } from '../../api/client';
import { t } from '../../i18n';

/**
 * Resumen de una relectura, solo con las partes que no son cero («2 nuevas, 1 retirada») o «Sin cambios».
 * @param result - Lo que cambió.
 * @returns El texto traducido.
 */
export function refreshSummary({ added, retired, changed }: RefreshResult): string {
  const parts: string[] = [];
  if (added.length > 0) parts.push(t(added.length === 1 ? 'refresh.addedOne' : 'refresh.addedMany', { n: added.length }));
  if (retired.length > 0) {
    parts.push(t(retired.length === 1 ? 'refresh.retiredOne' : 'refresh.retiredMany', { n: retired.length }));
  }
  if (changed.length > 0) {
    parts.push(t(changed.length === 1 ? 'refresh.changedOne' : 'refresh.changedMany', { n: changed.length }));
  }
  return parts.length > 0 ? parts.join(', ') : t('refresh.unchanged');
}
