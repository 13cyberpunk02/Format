import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../core/auth/auth.service';
import { PrintStatusService } from '../core/print-status.service';
import { translateCupsMessage } from '../shared/cups-messages';
import { isPrinterProblem, PRINTER_STATE_ICONS, printerKindIcon } from '../shared/printer-state';
import { t } from '../core/i18n/i18n';
import {FaIconComponent} from '@fortawesome/angular-fontawesome';

interface NavItem {
  label: () => string;
  link: string;
  icon: string;
  exact?: boolean;
}

@Component({
  selector: 'app-sidebar',
  imports: [RouterLink, RouterLinkActive, FaIconComponent],
  templateUrl: './sidebar.html',
})
export class Sidebar {
  protected readonly auth = inject(AuthService);

  protected readonly printStatus = inject(PrintStatusService);
  protected readonly t = t;
  protected readonly isProblem = isPrinterProblem;
  protected readonly translate = translateCupsMessage;
  protected readonly stateIcons = PRINTER_STATE_ICONS;
  protected readonly kindIcon = printerKindIcon;

  protected readonly mainItems: NavItem[] = [
    { label: () => t().nav.home, link: '/', icon: 'house', exact: true },
    { label: () => t().nav.newOrder, link: '/new', icon: 'plus' },
    { label: () => t().nav.myOrders, link: '/orders', icon: 'list-check' },
    { label: () => t().nav.queue, link: '/queue', icon: 'hourglass-half' },
  ];

  protected readonly adminItems: NavItem[] = [
    { label: () => t().nav.adminQueue, link: '/admin/queue', icon: 'print' },
    { label: () => t().nav.allOrders, link: '/admin/orders', icon: 'layer-group' },
    { label: () => t().nav.users, link: '/admin/users', icon: 'users' },
  ];

  /** «Иванов Иван Иванович» → «ИИ» */
  protected readonly initials = computed(() =>
    (this.auth.user()?.displayName ?? '')
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((word) => word[0].toUpperCase())
      .join(''),
  );
}
