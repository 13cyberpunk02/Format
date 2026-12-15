import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { TUI_BREAKPOINT, TuiButton, TuiDataList, TuiDialog, TuiDropdown, TuiHint, TuiIcon, TuiTitle } from '@taiga-ui/core';
import { TuiAvatar, TuiStatus } from '@taiga-ui/kit';
import { TuiHeader, TuiNavigation } from '@taiga-ui/layout';
import { filter, map } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';
import { t } from '../core/i18n/i18n';
import { PageHeader } from '../core/page-header';
import { PrintStatusService } from '../core/print-status.service';
import { translateCupsMessage } from '../shared/cups-messages';
import { isPrinterProblem } from '../shared/printer-state';
import { DrawingViewerDialog } from '../shared/ui/drawing-viewer';
import { LangSwitch } from '../shared/ui/lang-switch';
import { Rules } from '../shared/ui/rules-dialog';
import { ThemeSwitch } from '../shared/ui/theme-switch';

interface NavItem {
  label: () => string;
  link: string;
  icon: string;
  exact?: boolean;
}

const EXPANDED_KEY = 'format-nav-expanded';

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    TuiNavigation,
    TuiButton,
    TuiDataList,
    TuiDialog,
    TuiDropdown,
    TuiHint,
    TuiIcon,
    TuiTitle,
    TuiAvatar,
    TuiStatus,
    TuiHeader,
    ThemeSwitch,
    LangSwitch,
    Rules,
    DrawingViewerDialog,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Shell {
  protected readonly t = t;
  protected readonly auth = inject(AuthService);
  protected readonly header = inject(PageHeader);
  protected readonly printStatus = inject(PrintStatusService);
  protected readonly isProblem = isPrinterProblem;
  protected readonly translate = translateCupsMessage;

  private readonly breakpoint = inject(TUI_BREAKPOINT);
  protected readonly isMobile = computed(() => this.breakpoint() === 'mobile');

  protected readonly drawerOpen = signal(false);
  protected readonly userMenuOpen = signal(false);
  protected readonly rulesOpen = signal(false);
  protected readonly expanded = signal(localStorage.getItem(EXPANDED_KEY) !== 'false');

  private readonly url = toSignal(
    inject(Router).events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: inject(Router).url },
  );

  /** На экране нового задания кнопка «Новое задание» в шапке не нужна */
  protected readonly isNewOrder = computed(() => this.url().startsWith('/new'));

  protected readonly mainItems: NavItem[] = [
    { label: () => t().nav.home, link: '/', icon: '@tui.house', exact: true },
    { label: () => t().nav.newOrder, link: '/new', icon: '@tui.plus' },
    { label: () => t().nav.myOrders, link: '/orders', icon: '@tui.list-checks' },
    { label: () => t().nav.queue, link: '/queue', icon: '@tui.hourglass' },
  ];

  protected readonly adminItems: NavItem[] = [
    { label: () => t().nav.adminQueue, link: '/admin/queue', icon: '@tui.printer' },
    { label: () => t().nav.allOrders, link: '/admin/orders', icon: '@tui.layers' },
    { label: () => t().nav.users, link: '/admin/users', icon: '@tui.users' },
  ];

  protected readonly queueSize = computed(() => {
    const status = this.printStatus.status.hasValue() ? this.printStatus.status.value() : null;
    return status ? status.queue.waiting + status.queue.printing : 0;
  });

  /** Цвет точки состояния плоттера */
  protected readonly plotterTone = computed(() => {
    const plotter = this.printStatus.plotter();
    if (!plotter) return '';
    if (isPrinterProblem(plotter.state)) return 'tone-negative';
    return plotter.state === 'Printing' ? 'tone-active' : 'tone-ok';
  });

  /** «Иванов Иван Иванович» → «ИИ» */
  protected readonly initials = computed(() =>
    (this.auth.user()?.displayName ?? '')
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((word) => word[0].toUpperCase())
      .join(''),
  );

  protected toggleExpanded(): void {
    this.expanded.update((value) => !value);
    localStorage.setItem(EXPANDED_KEY, String(this.expanded()));
  }
}
