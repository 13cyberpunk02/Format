import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TuiTable } from '@taiga-ui/addon-table';
import { TuiButton, TuiIcon, TuiInput, TuiNotification, TuiTextfield, TuiTitle } from '@taiga-ui/core';
import { TuiPagination, TuiSegmented, TuiSkeleton } from '@taiga-ui/kit';
import { TuiBlockStatus, TuiCardLarge } from '@taiga-ui/layout';
import { Order, OrderStatus, Paged } from '../../core/api/models';
import { PageHeader } from '../../core/page-header';
import { formatDateTime, formatMeters, orderLabel } from '../../shared/format';
import { StatusChip } from '../../shared/ui/status-chip';
import { ACTIVE_STATUSES, isActive } from './order-status';
import { t } from '../../core/i18n/i18n';

type Filter = 'all' | 'active' | 'completed' | 'failed' | 'cancelled';

const FILTERS: { value: Filter; icon: string; statuses: OrderStatus[] }[] = [
  { value: 'all', icon: '@tui.layers', statuses: [] },
  { value: 'active', icon: '@tui.loader', statuses: ACTIVE_STATUSES },
  { value: 'completed', icon: '@tui.check', statuses: ['Completed'] },
  { value: 'failed', icon: '@tui.triangle-alert', statuses: ['Failed'] },
  { value: 'cancelled', icon: '@tui.ban', statuses: ['Cancelled'] },
];

const PAGE_SIZE = 20;
const REFRESH_MS = 10_000;

@Component({
  selector: 'app-orders-list',
  imports: [
    RouterLink,
    StatusChip,
    TuiTable,
    TuiButton,
    TuiIcon,
    TuiInput,
    TuiNotification,
    TuiTextfield,
    TuiTitle,
    TuiPagination,
    TuiSegmented,
    TuiSkeleton,
    TuiBlockStatus,
    TuiCardLarge,
  ],
  templateUrl: './orders-list.html',
  styleUrl: './orders-list.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrdersList {
  /** 'mine' - мои задания, 'all' - все заказы (для администратора). Приходит из data маршрута. */
  readonly scope = input<'mine' | 'all'>('mine');

  protected readonly isAll = computed(() => this.scope() === 'all');
  private readonly router = inject(Router);
  protected readonly skeletonRows = [0, 1, 2, 3, 4];
  protected readonly skeletonCols = computed(() => Array.from({ length: this.isAll() ? 7 : 6 }, (_, i) => i));

  protected readonly t = t;
  protected readonly filters = FILTERS;
  protected readonly filter = signal<Filter>('all');
  protected readonly filterIndex = computed(() => FILTERS.findIndex((f) => f.value === this.filter()));
  protected readonly page = signal(1);
  protected readonly search = signal('');

  protected readonly orderLabel = orderLabel;
  protected readonly formatDateTime = formatDateTime;
  protected readonly formatMeters = formatMeters;

  protected readonly orders = httpResource<Paged<Order>>(() => {
    const statuses = FILTERS.find((f) => f.value === this.filter())!.statuses;
    return {
      url: this.isAll() ? '/api/print/admin/orders' : '/api/print/orders',
      params: {
        page: this.page(),
        pageSize: PAGE_SIZE,
        ...(statuses.length > 0 ? { status: statuses } : {}),
        ...(this.isAll() && this.search() ? { search: this.search() } : {}),
      },
    };
  });

  protected readonly totalPages = computed(() =>
    this.orders.hasValue() ? Math.max(1, Math.ceil(this.orders.value().total / PAGE_SIZE)) : 1,
  );

  constructor() {
    const header = inject(PageHeader);
    effect(() =>
      this.isAll()
        ? header.set(() => t().nav.admin, () => t().orders.allJobs)
        : header.set(() => t().orders.print, () => t().nav.myOrders),
    );

    effect((onCleanup) => {
      const hasActive = this.orders.hasValue() && this.orders.value().items.some((o) => isActive(o.status));
      if (!hasActive) return;

      const timer = setInterval(() => this.orders.reload(), REFRESH_MS);
      onCleanup(() => clearInterval(timer));
    });
  }

  protected open(order: Order): void {
    void this.router.navigate(['/orders', order.id]);
  }

  protected setFilter(filter: Filter): void {
    this.filter.set(filter);
    this.page.set(1);
  }

  protected applySearch(value: string): void {
    this.search.set(value.trim());
    this.page.set(1);
  }

  protected formatsOf(order: Order): string {
    const formats = [...new Set(order.items.map((item) => item.format))];
    return formats.length > 3 ? `${formats.slice(0, 3).join(', ')}…` : formats.join(', ');
  }
}
