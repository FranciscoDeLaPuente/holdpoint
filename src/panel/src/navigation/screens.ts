import { Role } from '../domain/enums';

export type Screen = {
  path: string;
  textKey: string;
  roles: Role[];
};

// Pantallas del menú, en el orden en que se muestran (EXPERIENCE.md → Roles y permisos en la UI).
export const screens = {
  inbox: { path: '/inbox', textKey: 'screen.inbox', roles: [Role.Approver] },
  servers: { path: '/servers', textKey: 'screen.servers', roles: [Role.Admin] },
  sessions: { path: '/sessions', textKey: 'screen.sessions', roles: [Role.Approver, Role.Auditor] },
  settings: { path: '/settings', textKey: 'screen.settings', roles: [Role.Admin] },
} as const satisfies Record<string, Screen>;

const menu: Screen[] = [screens.inbox, screens.servers, screens.sessions, screens.settings];

// Con varios roles se suman los permisos.
export function canAccess(screen: Screen, roles: Role[]): boolean {
  return screen.roles.some((role) => roles.includes(role));
}

export function visibleScreens(roles: Role[]): Screen[] {
  return menu.filter((screen) => canAccess(screen, roles));
}

// Pantalla inicial: responsable, luego administrador y luego auditor.
export function initialScreen(roles: Role[]): Screen | undefined {
  if (roles.includes(Role.Approver)) return screens.inbox;
  if (roles.includes(Role.Admin)) return screens.servers;
  if (roles.includes(Role.Auditor)) return screens.sessions;
  return undefined;
}
