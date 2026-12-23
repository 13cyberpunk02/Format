import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TuiButton, TuiCell, TuiDialogService, TuiHint, TuiIcon, TuiLoader, TuiNotification, TuiTitle } from '@taiga-ui/core';
import { TUI_CONFIRM, TuiBadge, TuiButtonLoading, TuiConfirmData, TuiStatus } from '@taiga-ui/kit';
import { TuiBlockStatus, TuiCardLarge, TuiHeader } from '@taiga-ui/layout';
import { firstValueFrom } from 'rxjs';
import { JobStatus } from '../../core/api/models';
import { StatusChip } from '../../shared/ui/status-chip';
import { DrawingsApi } from '../../core/api/drawings.api';
import { Order, OrderItem } from '../../core/api/models';
import { PrintApi } from '../../core/api/print.api';
import { problemMessage } from '../../core/api/problem';
import { FormatsService } from '../../core/formats.service';
import { PageHeader } from '../../core/page-header';
import { saveBlob } from '../../shared/files';
import { formatDateTime, formatMeters, orderLabel } from '../../shared/format';
import { DrawingViewer } from '../../shared/ui/drawing-viewer.service';
import { SheetThumb } from '../../shared/ui/sheet-thumb';
import { buildTimeline, isActive, isRoutineMessage, translateCupsMessage } from './order-status';
import { t } from '../../core/i18n/i18n';

const REFRESH_MS = 5_000;

@Component({
  selector: 'app-order-card',
  imports: [
    RouterLink,
    SheetThumb,
    StatusChip,
    TuiButton,
    TuiButtonLoading,
    TuiCell,
    TuiHint,
    TuiIcon,
    TuiLoader,
    TuiNotification,
    TuiTitle,
    TuiBadge,
    TuiStatus,
    TuiBlockStatus,
    TuiCardLarge,
    TuiHeader,
  ],
  templateUrl: './order-card.html',
  styleUrl: './order-card.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderCard {
  /** Из адреса /orders/:id */
  readonly id = input.required<string>();

  private readonly printApi = inject(PrintApi);
  private readonly drawingsApi = inject(DrawingsApi);
  private readonly viewer = inject(DrawingViewer);
  protected readonly formats = inject(FormatsService);
  private readonly dialogs = inject(TuiDialogService);

  protected readonly jobAppearance: Record<JobStatus, string> = {
    Pending: 'neutral',
    Completed: 'positive',
    Failed: 'negative',
    Cancelled: 'neutral',
    Replaced: 'neutral',
  };

  protected readonly order = httpResource<Order>(() => `/api/print/orders/${this.id()}`);

  protected readonly timeline = computed(() => (this.order.hasValue() ? buildTimeline(this.order.value()) : []));
  protected readonly canCancel = computed(
    () => this.order.hasValue() && ['Queued', 'Printing'].includes(this.order.value().status),
  );
  protected readonly canRetry = computed(() => this.order.hasValue() && this.order.value().status === 'Failed');

  protected readonly busy = signal(false);
  protected readonly actionError = signal<string | null>(null);
  protected readonly fileError = signal<string | null>(null);

  protected readonly orderLabel = orderLabel;
  protected readonly formatDateTime = formatDateTime;
  protected readonly formatMeters = formatMeters;
  protected readonly t = t;
  protected readonly translate = translateCupsMessage;
  protected readonly isRoutine = isRoutineMessage;

  constructor() {
    const header = inject(PageHeader);
    this.formats.load();

    // Заголовок - как только заказ загрузился
    effect(() => {
      if (this.order.hasValue()) {
        const order = this.order.value();
        header.set(
          () => t().nav.myOrders,
          () => `${orderLabel(order.number)} · ${order.title || t().common.untitledLower}`,
        );
      } else {
        header.set(() => t().nav.myOrders, () => t().order.title);
      }
    });

    // Пока заказ не завершён - обновляем каждые 5 секунд
    effect((onCleanup) => {
      if (!this.order.hasValue() || !isActive(this.order.value().status)) return;
      const timer = setInterval(() => this.order.reload(), REFRESH_MS);
      onCleanup(() => clearInterval(timer));
    });
  }

  /** Отмена - только после подтверждения: уже напечатанное останется, а остальное не вернуть */
  protected async confirmCancel(): Promise<void> {
    const data: TuiConfirmData = {
      content: t().order.cancelConfirm,
      yes: t().order.yesCancel,
      no: t().order.no,
      appearance: 'primary-destructive',
    };
    const confirmed = await firstValueFrom(
      this.dialogs.open<boolean>(TUI_CONFIRM, { label: t().order.cancel, size: 's', data }),
      { defaultValue: false },
    );
    if (confirmed) {
      await this.runAction(() => this.printApi.cancel(this.id()), t().order.cancelFailed);
    }
  }

  protected async retry(): Promise<void> {
    await this.runAction(() => this.printApi.retry(this.id()), t().order.retryFailed);
  }

  protected async download(item: OrderItem): Promise<void> {
    this.fileError.set(null);
    try {
      const file = await this.drawingsApi.fetchFile(item.drawingId, true);
      saveBlob(file.blob, file.fileName);
    } catch (error) {
      this.fileError.set(problemMessage(error, t().order.fileFailed));
    }
  }

  /** Открыть лист в просмотре приложения - там же видны его размер и отклонение от формата. */
  protected view(item: OrderItem, items: OrderItem[]): void {
    this.fileError.set(null);
    this.viewer.show({
      // В заказе может быть несколько листов одного файла - различаем их по номеру
      fileName: items.filter((other) => other.fileName === item.fileName).length > 1 ? t().order.fileWithSheet(item.fileName, item.pageNumber) : item.fileName,
      load: () => this.drawingsApi.file(item.drawingId),
      format: item.format,
    });
  }

  private async runAction(action: () => Promise<unknown>, fallback: string): Promise<void> {
    this.busy.set(true);
    this.actionError.set(null);
    try {
      await action();
      this.order.reload();
    } catch (error) {
      this.actionError.set(problemMessage(error, fallback));
    } finally {
      this.busy.set(false);
    }
  }
}
