import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject } from '@angular/core';
import { TuiButton, TuiCell, TuiIcon, TuiLoader, TuiNotification, TuiTitle } from '@taiga-ui/core';
import { TuiAvatar, TuiBadge, TuiProgress, TuiSkeleton, TuiStatus } from '@taiga-ui/kit';
import { TuiBlockStatus, TuiCardLarge, TuiHeader } from '@taiga-ui/layout';
import { RouterLink } from '@angular/router';
import { Order, Paged, PrintSummary } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { PageHeader } from '../../core/page-header';
import { PrintStatusService } from '../../core/print-status.service';
import { translateCupsMessage } from '../../shared/cups-messages';
import { formatDateTime, formatMeters, orderLabel } from '../../shared/format';
import { isPrinterProblem, printerAppearance, printerKindIcon } from '../../shared/printer-state';
import { t } from '../../core/i18n/i18n';
import { StatusChip } from '../../shared/ui/status-chip';
import { isActive } from '../orders/order-status';

const REFRESH_MS = 10_000;

@Component({
  selector: 'app-home',
  imports: [
    RouterLink,
    StatusChip,
    TuiButton,
    TuiCell,
    TuiIcon,
    TuiLoader,
    TuiNotification,
    TuiTitle,
    TuiAvatar,
    TuiBadge,
    TuiProgress,
    TuiSkeleton,
    TuiStatus,
    TuiBlockStatus,
    TuiCardLarge,
    TuiHeader,
  ],
  templateUrl: './home.html',
  styleUrl: './home.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Home {
  protected readonly printStatus = inject(PrintStatusService);
  protected readonly skeletonRows = [0, 1, 2];
  protected readonly kindIcon = printerKindIcon;
  protected readonly printerAppearance = printerAppearance;

  /** Полночь первого числа по местному времени - в UTC, без плюса в адресе. */
  private readonly monthStart = (() => {
    const now = new Date();
    return new Date(now.getFullYear(), now.getMonth(), 1).toISOString();
  })();

  protected readonly summary = httpResource<PrintSummary>(() => ({
    url: '/api/print/summary',
    params: { since: this.monthStart },
  }));

  protected readonly recent = httpResource<Paged<Order>>(() => ({
    url: '/api/print/orders',
    params: { pageSize: 5 },
  }));

  protected readonly stats = computed(() => {
    const summary = this.summary.hasValue() ? this.summary.value() : null;
    const text = t().home;
    return [
      { label: text.active, note: text.activeNote, icon: '@tui.loader', value: summary ? String(summary.active) : '-', accent: true },
      { label: text.printed, note: text.thisMonth, icon: '@tui.circle-check', value: summary ? String(summary.completedSince) : '-', accent: false },
      { label: text.rollUsage, note: text.thisMonth, icon: '@tui.scroll-text', value: summary ? formatMeters(summary.rollMmSince) : '-', accent: false },
    ];
  });

  protected readonly orderLabel = orderLabel;
  protected readonly formatDateTime = formatDateTime;
  protected readonly t = t;
  protected readonly isProblem = isPrinterProblem;
  protected readonly translate = translateCupsMessage;

  constructor() {
    const user = inject(AuthService).user();
    inject(PageHeader).set(
      () => t().home.crumb(greeting(), firstName(user?.displayName ?? '')),
      () => t().home.title,
    );

    // Пока среди последних заказов есть незавершённые - обновляем и список, и сводку
    effect((onCleanup) => {
      const hasActive = this.recent.hasValue() && this.recent.value().items.some((o) => isActive(o.status));
      if (!hasActive) return;

      const timer = setInterval(() => {
        this.recent.reload();
        this.summary.reload();
      }, REFRESH_MS);
      onCleanup(() => clearInterval(timer));
    });
  }
}

function greeting(): string {
  const hour = new Date().getHours();
  const text = t().home;
  if (hour < 5) return text.night;
  if (hour < 12) return text.morning;
  if (hour < 18) return text.day;
  return text.evening;
}

function firstName(displayName: string): string {
  const words = displayName.trim().split(/\s+/);
  return words.length >= 2 ? words[1] : words[0];
}
