import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { QueueEntry } from '../../core/api/models';
import { formatDateTime, formatMeters, orderLabel } from '../../shared/format';
import { ORDER_STATUS_LABELS } from '../orders/order-status';

/** Строка очереди одного принтера: заказ и сколько ему там осталось напечатать. */
export interface QueueRowData {
  entry: QueueEntry;
  /** Место в очереди этого принтера, с единицы. */
  position: number;
  /** Листов рулона или документов. */
  left: number;
}

/** Одна строка общей очереди. Своё задание - ссылка на карточку, чужое - просто текст. */
@Component({
  selector: 'app-queue-row',
  imports: [RouterLink],
  template: `
    @let entry = row().entry;
    <div
      class="flex items-start gap-3 rounded-panel border p-3.5"
      [class]="entry.isMine ? 'border-acc-bd-2 bg-acc-soft' : 'border-line bg-surf-1'"
    >
      <span class="grid size-7 shrink-0 place-items-center rounded-full bg-chip font-mono text-xs text-ink-4">
        {{ row().position }}
      </span>

      <div class="flex min-w-0 flex-1 flex-col gap-1">
        <div class="flex items-baseline justify-between gap-2.5">
          <span class="truncate text-ui font-medium">
            @if (entry.isMine && entry.orderId) {
              <a class="text-ink no-underline hover:text-acc-hi" [routerLink]="['/orders', entry.orderId]">
                {{ orderLabel(entry.number) }} · {{ entry.title || 'без названия' }}
              </a>
            } @else {
              {{ orderLabel(entry.number) }} · {{ entry.createdByName }}
            }
          </span>
          <span class="shrink-0 font-mono text-[11.5px]" [class]="entry.status === 'Printing' ? 'text-acc-t' : 'text-ink-6'">
            {{ row().left }} {{ unit() }}
          </span>
        </div>

        <span class="truncate text-xs text-ink-6">
          @if (entry.isMine) {
            <span class="text-acc-t">ваше задание</span> ·
          } @else if (entry.createdByDepartment) {
            {{ entry.createdByDepartment }} ·
          }
          {{ statusLabels[entry.status] }} · создано {{ formatDateTime(entry.createdAt) }}
          @if (showRoll() && entry.status !== 'Printing') {
            · {{ formatMeters(entry.rollLengthMm) }} рулона
          }
        </span>

        @if (entry.status === 'Printing' && row().position === 1 && printerWorks()) {
          <div class="mt-1 h-1.5 overflow-hidden rounded-full bg-line">
            <div
              class="h-full w-full animate-barmove rounded-full bg-[repeating-linear-gradient(115deg,var(--acc-d)_0_10px,var(--acc)_10px_20px)] bg-size-[28px_100%]"
            ></div>
          </div>
        }
      </div>
    </div>
  `,
})
export class QueueRow {
  readonly row = input.required<QueueRowData>();
  /** «листа», «документов» - уже в нужном падеже. */
  readonly unit = input.required<string>();
  /** Показывать ли расход рулона: имеет смысл только в очереди плоттера. */
  readonly showRoll = input(false);
  /** Принтер исправен: бегущую полоску «печатается» показываем, только если он действительно может печатать. */
  readonly printerWorks = input(true);

  protected readonly orderLabel = orderLabel;
  protected readonly formatDateTime = formatDateTime;
  protected readonly formatMeters = formatMeters;
  protected readonly statusLabels = ORDER_STATUS_LABELS;
}
