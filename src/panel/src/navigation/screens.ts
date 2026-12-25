import { Role } from '../domain/enums';

/** Pantalla del menú: su ruta, la clave de su texto y los roles que la ven. */
export type Screen = {
  path: string;
  textKey: string;
  roles: Role[];
};

/** Pantallas del menú, en el orden en que se muestran (EXPERIENCE.md → Roles y permisos en la UI). */
export const screens = {
  inbox: { path: '/inbox', textKey: 'screen.inbox', roles: [Role.Approver] },
  servers: { path: '/servers', textKey: 'screen.servers', roles: [Role.Admin] },
  sessions: { path: '/sessions', textKey: 'screen.sessions', roles: [Role.Approver, Role.Auditor] },
  settings: { path: '/settings', textKey: 'screen.settings', roles: [Role.Admin] },
} as const satisfies Record<string, Screen>;

const menu: Screen[] = [screens.inbox, screens.servers, screens.sessions, screens.settings];

/**
 * Con varios roles se suman los permisos.
 * @param screen - Pantalla a la que se quiere entrar.
 * @param roles - Roles del usuario.
 * @returns `true` si alguno de los roles la ve.
 */
export function canAccess(screen: Screen, roles: Role[]): boolean {
  return screen.roles.some((role) => roles.includes(role));
}

/**
 * Pantallas del menú que ven los roles dados, en orden.
 * @param roles - Roles del usuario.
 * @returns Las pantallas visibles.
 */
export function visibleScreens(roles: Role[]): Screen[] {
  return menu.filter((screen) => canAccess(screen, roles));
}

/**
 * Pantalla inicial: responsable, luego administrador y luego auditor.
 * @param roles - Roles del usuario.
 * @returns La pantalla inicial, o `undefined` si ningún rol tiene una.
 */
export function initialScreen(roles: Role[]): Screen | undefined {
  if (roles.includes(Role.Approver)) return screens.inbox;
  if (roles.includes(Role.Admin)) return screens.servers;
  if (roles.includes(Role.Auditor)) return screens.sessions;
  return undefined;
}
