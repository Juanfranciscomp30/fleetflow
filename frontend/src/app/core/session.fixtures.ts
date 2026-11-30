import { Role, Session, SESSION_KEY } from './session';

/** Sesión de ejemplo para los tests (spec 012). */
export function fakeSession(role: Role = 'Admin', expiresInMs = 60 * 60 * 1000): Session {
  return {
    accessToken: `token-${role}`,
    expiresAt: new Date(Date.now() + expiresInMs).toISOString(),
    user: {
      userId: 'u1',
      email: 'ana@acme.es',
      fullName: 'Ana Pérez',
      role,
      tenantId: 't1',
      companyName: 'Autocares Acme',
    },
  };
}

/** Guarda la sesión como lo haría la app antes de arrancar. */
export function storeSession(session: Session): Session {
  localStorage.setItem(SESSION_KEY, JSON.stringify(session));
  return session;
}
