import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TuiAvatar, TuiBadge, TuiProgress } from '@taiga-ui/kit';
import { RouterLink } from '@angular/router';
import { QueueEntry } from '../../core/api/models';
import { formatDateTime, formatMeters, orderLabel } from '../../shared/format';
import { t } from '../../core/i18n/i18n';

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
  imports: [RouterLink, TuiAvatar, TuiBadge, TuiProgress],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    .row {
      display: flex;
      align-items: flex-start;
      gap: 0.75rem;
    }
    .mine {
      background: var(--tui-status-positive-pale);
    }
    .body {
      display: flex;
      flex: 1;
      min-inline-size: 0;
      flex-direction: column;
      gap: 0.25rem;
    }
    a {
      color: inherit;
      text-decoration: none;
    }
    a:hover {
      text-decoration: underline;
    }
    .you {
      color: var(--tui-text-positive);
      font-weight: 600;
    }
    .progress {
      margin-block-start: 0.25rem;
    }
  `,
  template: `
    @let entry = row().entry;
    <div class="app-item row" [class.mine]="entry.isMine">
      <span tuiAvatar size="xs" appearance="secondary" class="nums">{{ row().position }}</span>

      <div class="body">
        <span class="app-item-head">
          <span class="truncate">
            @if (entry.isMine && entry.orderId) {
              <a [routerLink]="['/orders', entry.orderId]">{{ orderLabel(entry.number) }} · {{ entry.title || t().common.untitledLower }}</a>
            } @else {
              {{ orderLabel(entry.number) }} · {{ entry.createdByName }}
            }
          </span>
          <span tuiBadge size="s" class="nums" [appearance]="entry.status === 'Printing' ? 'info' : 'neutral'">{{ row().left }} {{ unit() }}</span>
        </span>

        <span class="app-item-meta truncate">
          @if (entry.isMine) {
            <span class="you">{{ t().queue.mine }}</span> ·
          } @else if (entry.createdByDepartment) {
            {{ entry.createdByDepartment }} ·
          }
          {{ t().orderStatus[entry.status] }} · {{ t().queue.created(formatDateTime(entry.createdAt)) }}
          @if (showRoll() && entry.status !== 'Printing') {
            {{ t().queue.roll(formatMeters(entry.rollLengthMm)) }}
          }
        </span>

        @if (entry.status === 'Printing' && row().position === 1 && printerWorks()) {
          <progress tuiProgressBar size="xs" class="progress"></progress>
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
  protected readonly t = t;
}
