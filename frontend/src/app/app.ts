import {
  Component,
  computed,
  effect,
  ElementRef,
  HostListener,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthService } from './core/auth.service';
import { Role, ROLE_LABELS } from './core/session';
import { Icon, IconName } from './design/icon';
import { ToastHost } from './design/toast-host';
import { ThemeService } from './design/theme.service';
import { InstallButton, IosInstallHelp, OfflineBanner } from './pwa/pwa-ui';

interface MenuLink {
  path: string;
  label: string;
  icon: IconName;
  roles: Role[];
}

/** Menú de la barra lateral; los roles coinciden con los de app.routes.ts (spec 012, CA-11). */
const MENU: MenuLink[] = [
  { path: '/inicio', label: 'Inicio', icon: 'home', roles: ['Admin', 'Office'] },
  { path: '/flota', label: 'Flota', icon: 'bus', roles: ['Admin', 'Office'] },
  { path: '/rutas', label: 'Rutas', icon: 'route', roles: ['Admin', 'Office'] },
  { path: '/mapa', label: 'Mapa en vivo', icon: 'map', roles: ['Admin', 'Office'] },
  { path: '/conductor', label: 'Mi ruta', icon: 'route', roles: ['Driver'] },
  {
    path: '/incidencias',
    label: 'Incidencias',
    icon: 'alert',
    roles: ['Admin', 'Office', 'Driver'],
  },
  { path: '/facturas', label: 'Facturas', icon: 'receipt', roles: ['Admin', 'Office'] },
  { path: '/clientes', label: 'Clientes', icon: 'users', roles: ['Admin', 'Office'] },
  { path: '/datos-fiscales', label: 'Datos fiscales', icon: 'shield', roles: ['Admin', 'Office'] },
];

/** Estructura de la app (spec 014): barra lateral + cabecera con sesión; pantalla completa sin ella. */
@Component({
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    Icon,
    ToastHost,
    OfflineBanner,
    InstallButton,
    IosInstallHelp,
  ],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly theme = inject(ThemeService);

  protected readonly user = this.auth.user;
  protected readonly menuOpen = signal(false);
  private readonly menuToggle = viewChild<ElementRef<HTMLButtonElement>>('menuToggle');

  constructor() {
    // Si la sesión termina por caducidad, 401 u otra pestaña, el cajón no debe reaparecer abierto.
    effect(() => {
      if (!this.user()) {
        this.menuOpen.set(false);
      }
    });
  }

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.router.url),
    ),
    { initialValue: this.router.url },
  );

  /** Página pública de la familia (spec 021): nunca lleva menú, aunque haya sesión en el navegador. */
  protected readonly shellUser = computed(() =>
    this.url().startsWith('/seguimiento/') ? null : this.user(),
  );

  protected readonly roleLabel = computed(() => {
    const user = this.user();
    return user ? ROLE_LABELS[user.role] : '';
  });
  protected readonly initials = computed(() =>
    (this.user()?.fullName ?? '')
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((word) => word[0].toUpperCase())
      .join(''),
  );
  protected readonly links = computed(() => {
    const user = this.user();
    return user ? MENU.filter((link) => link.roles.includes(user.role)) : [];
  });
  protected readonly currentLabel = computed(() => {
    const path = this.url().split(/[?#]/)[0];
    return MENU.find((link) => path === link.path || path.startsWith(`${link.path}/`))?.label ?? '';
  });

  protected toggleMenu(): void {
    this.menuOpen.update((open) => !open);
    if (this.menuOpen()) {
      // Lleva el foco a la primera opción del menú para poder navegar con teclado.
      queueMicrotask(() =>
        document.querySelector<HTMLAnchorElement>('#menu-principal .menu a')?.focus(),
      );
    }
  }

  protected closeMenu(): void {
    this.menuOpen.set(false);
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    if (this.menuOpen()) {
      this.closeMenu();
      this.menuToggle()?.nativeElement.focus();
    }
  }

  /** El <base href="/"> haría que "#contenido" recargase la app: se mueve el foco a mano. */
  protected skipToContent(event: Event): void {
    event.preventDefault();
    document.getElementById('contenido')?.focus();
  }

  protected logout(): void {
    this.closeMenu();
    this.auth.logout();
  }
}
