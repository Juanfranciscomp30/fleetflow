import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { Role, ROLE_LABELS } from './core/session';

interface MenuLink {
  path: string;
  label: string;
  roles: Role[];
}

/** Menú de la barra superior; los roles coinciden con los de app.routes.ts (spec 012, CA-11). */
const MENU: MenuLink[] = [
  { path: '/flota', label: 'Flota', roles: ['Admin', 'Office'] },
  { path: '/incidencias', label: 'Incidencias', roles: ['Admin', 'Office', 'Driver'] },
  { path: '/facturas', label: 'Facturas', roles: ['Admin', 'Office'] },
];

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  private readonly auth = inject(AuthService);

  protected readonly user = this.auth.user;
  protected readonly roleLabel = computed(() => {
    const user = this.user();
    return user ? ROLE_LABELS[user.role] : '';
  });
  protected readonly links = computed(() => {
    const user = this.user();
    return user ? MENU.filter((link) => link.roles.includes(user.role)) : [];
  });

  protected logout(): void {
    this.auth.logout();
  }
}
