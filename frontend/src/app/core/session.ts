/** Roles del MVP tal y como los devuelve la API (spec 01). En pantalla se muestran en español. */
export type Role = 'Admin' | 'Office' | 'Driver';

/** Perfil del usuario: respuesta de GET /api/me. */
export interface Me {
  userId: string;
  email: string;
  fullName: string;
  role: Role;
  tenantId: string;
  companyName: string;
}

/** Sesión guardada en localStorage (spec 012). */
export interface Session {
  accessToken: string;
  /** Fecha ISO 8601 en la que caduca el JWT. */
  expiresAt: string;
  user: Me;
}

/** Cuerpo de POST /api/tenants. */
export interface RegisterCompany {
  companyName: string;
  taxId: string;
  adminFullName: string;
  adminEmail: string;
  adminPassword: string;
}

export const SESSION_KEY = 'fleetflow.session';

export const ROLES: readonly Role[] = ['Admin', 'Office', 'Driver'];

/** Solo los roles del MVP abren sesión; cualquier otro (p. ej. Family) no tiene pantallas. */
export function isRole(value: unknown): value is Role {
  return typeof value === 'string' && (ROLES as readonly string[]).includes(value);
}

export const ROLE_LABELS: Record<Role, string> = {
  Admin: 'Administración',
  Office: 'Oficina',
  Driver: 'Conductor',
};

/** Página de inicio de cada rol: la primera pantalla que puede usar. */
export function homeFor(role: Role): string {
  return role === 'Driver' ? '/incidencias' : '/flota';
}

/** Devuelve la URL solo si es una ruta interna de la app; si no, null (evita redirecciones abiertas). */
export function safeReturnUrl(url: string | null | undefined): string | null {
  if (!url || !url.startsWith('/') || url.startsWith('//') || url.startsWith('/\\')) {
    return null;
  }

  // Volver a /login o /registro tras entrar no tiene sentido.
  return /^\/(login|registro)(?:[/?#]|$)/.test(url) ? null : url;
}
