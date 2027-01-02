import { useEffect, useState } from 'react';
import type { Tool } from '../../api/client';
import { PolicySource, type Policy } from '../../domain/enums';
import { t } from '../../i18n';
import { policyText } from '../../i18n/policy';

type Notice = { policy: Policy; announced?: boolean };

/**
 * Dice si una política propuesta ha pasado a ser otra. Una manual nunca se recalcula.
 * @param tool - Herramienta como queda.
 * @param before - Política que tenía.
 * @returns `true` si hay que avisarlo.
 */
export const isRecalculated = (tool: Tool, before: Policy) =>
  tool.policySource === PolicySource.Proposed && tool.policy !== before;

/**
 * Avisos de las políticas propuestas que recalcula una acción del usuario: qué filas lo muestran y qué dice la región
 * del lector de pantalla. Un aviso no se ve si la política es manual, si ya es otra o si hay un cambio de política
 * pendiente en la herramienta, y no se anuncia hasta que se ve.
 * @param serverId - Servidor que está en pantalla.
 * @param tools - Herramientas en pantalla.
 * @param hasPendingPolicy - Dice si una herramienta tiene un cambio de política sin responder.
 * @returns Los avisos a la vista por id de herramienta, lo que hay que anunciar (con un id que cambia en cada
 * anuncio) y cómo poner, quitar y sustituir avisos.
 */
export function useRecalculated(
  serverId: string,
  tools: Tool[] | undefined,
  hasPendingPolicy: (toolId: string) => boolean,
) {
  const [notices, setNotices] = useState<Record<string, Notice>>({});
  const [announcement, setAnnouncement] = useState({ id: 0, text: '' });
  // Detrás de un diálogo modal no se anuncia nada: se espera a que se cierre. Es el servidor cuyo diálogo está
  // abierto: al pasar a otro, su diálogo no se ve y no retiene nada.
  const [heldServer, setHeldServer] = useState<string>();
  const shown = (tools ?? []).filter((tool) => {
    const notice = notices[tool.id];
    return notice?.policy === tool.policy && tool.policySource === PolicySource.Proposed && !hasPendingPolicy(tool.id);
  });
  // Un id nuevo hace que se vuelva a anunciar aunque el texto sea el mismo que antes.
  const announce = (text: string) => setAnnouncement(({ id }) => ({ id: id + 1, text }));

  useEffect(() => {
    const fresh = shown.filter((tool) => !notices[tool.id].announced);
    if (heldServer === serverId || fresh.length === 0) return;
    announce(
      fresh.length === 1
        ? t('server.recalculatedOne', { policy: policyText(fresh[0].policy) })
        : t('server.recalculatedMany', { n: fresh.length }),
    );
    setNotices((all) => ({
      ...all,
      ...Object.fromEntries(fresh.map((tool) => [tool.id, { ...all[tool.id], announced: true }])),
    }));
  });

  return {
    visible: Object.fromEntries(shown.map((tool) => [tool.id, tool.policy])),
    announcement,
    /** Si la herramienta ya avisa de esa política, no cambia nada: no se anuncia dos veces. */
    add: (toolId: string, policy: Policy) =>
      setNotices((all) => (all[toolId]?.policy === policy ? all : { ...all, [toolId]: { policy } })),
    /** El usuario cambia algo en la herramienta: su aviso ya no vale. */
    forget: (toolId: string) => {
      announce('');
      setNotices(({ [toolId]: _, ...rest }) => rest);
    },
    /**
     * Una relectura sustituye los avisos por los suyos, que quedan sin anunciar hasta que se cierre su diálogo. Los de
     * `kept` se conservan como estaban, sin volver a anunciarse, salvo que la relectura traiga otra política.
     */
    replace: (policies: Record<string, Policy>, kept: string[]) => {
      setHeldServer(serverId);
      announce('');
      setNotices((all) => {
        const next: Record<string, Notice> = Object.fromEntries(
          Object.entries(policies).map(([toolId, policy]) => [toolId, { policy }]),
        );
        for (const toolId of kept) {
          const notice = all[toolId];
          if (notice && (policies[toolId] ?? notice.policy) === notice.policy) next[toolId] = notice;
        }
        return next;
      });
    },
    /** Se ha cerrado el diálogo de la relectura. */
    release: () => setHeldServer(undefined),
  };
}
