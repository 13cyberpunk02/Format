import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject } from '@angular/core';
import { TuiLoader, TuiNotification, TuiTitle } from '@taiga-ui/core';
import { TuiBadge, TuiStatus } from '@taiga-ui/kit';
import { TuiCardLarge, TuiHeader } from '@taiga-ui/layout';
import { QueueEntry, SharedQueue as SharedQueueData } from '../../core/api/models';
import { PageHeader } from '../../core/page-header';
import { PrintStatusService } from '../../core/print-status.service';
import { translateCupsMessage } from '../../shared/cups-messages';
import { orderLabel } from '../../shared/format';
import { isPrinterProblem, printerAppearance } from '../../shared/printer-state';
import { t } from '../../core/i18n/i18n';
import { QueueRow, QueueRowData } from './queue-row';

const REFRESH_MS = 10_000;

/** Что стоит перед первым заданием пользователя на этом принтере. */
interface Ahead {
  number: number;
  orders: number;
  units: number;
}

/**
 * Общая очередь печати - для всех сотрудников, только посмотреть.
 * Чужие задания показаны без названий и без ссылок: открыть или отменить их отсюда нельзя.
 */
@Component({
  selector: 'app-shared-queue',
  imports: [QueueRow, TuiLoader, TuiNotification, TuiTitle, TuiBadge, TuiStatus, TuiCardLarge, TuiHeader],
  templateUrl: './shared-queue.html',
  styleUrl: './shared-queue.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SharedQueue {
  private readonly printStatus = inject(PrintStatusService);

  protected readonly queue = httpResource<SharedQueueData>(() => '/api/print/queue');

  private readonly orders = computed(() => (this.queue.hasValue() ? this.queue.value().orders : []));

  protected readonly plotter = computed(() => rowsFor(this.orders(), (entry) => entry.plotterSheetsLeft));
  protected readonly office = computed(() => rowsFor(this.orders(), (entry) => entry.officeJobsLeft));

  protected readonly plotterAhead = computed(() => aheadOfMine(this.plotter()));
  protected readonly officeAhead = computed(() => aheadOfMine(this.office()));

  protected readonly hasMine = computed(() => this.orders().some((entry) => entry.isMine));

  protected readonly printers = computed(() => {
    const status = this.printStatus.status;
    const list = status.hasValue() ? status.value().printers : [];
    return {
      plotter: list.find((printer) => printer.key === 'plotter') ?? null,
      office: list.find((printer) => printer.key === 'office') ?? null,
    };
  });

  /** Две колонки - плоттер и МФУ - одним списком, чтобы разметка была одна */
  protected readonly columns = computed(() => [
    {
      key: 'plotter' as const,
      state: this.printers().plotter,
      fallbackName: t().queue.plotter,
      rows: this.plotter(),
      ahead: this.plotterAhead(),
    },
    {
      key: 'office' as const,
      state: this.printers().office,
      fallbackName: t().queue.office,
      rows: this.office(),
      ahead: this.officeAhead(),
    },
  ]);

  protected readonly printerAppearance = printerAppearance;
  protected readonly orderLabel = orderLabel;
  protected readonly t = t;
  protected readonly isProblem = isPrinterProblem;
  protected readonly translate = translateCupsMessage;

  constructor() {
    inject(PageHeader).set(() => t().orders.print, () => t().nav.queue);

    // Пока экран открыт, очередь обновляется сама
    effect((onCleanup) => {
      const timer = setInterval(() => {
        this.queue.reload();
        this.printStatus.status.reload();
      }, REFRESH_MS);
      onCleanup(() => clearInterval(timer));
    });
  }

}

/** Очередь одного принтера: только заказы, которым на нём ещё есть что печатать. */
function rowsFor(orders: QueueEntry[], leftOn: (entry: QueueEntry) => number): QueueRowData[] {
  return orders
    .filter((entry) => leftOn(entry) > 0)
    .map((entry, index) => ({ entry, position: index + 1, left: leftOn(entry) }));
}

function aheadOfMine(rows: QueueRowData[]): Ahead | null {
  const index = rows.findIndex((row) => row.entry.isMine);
  if (index < 0) return null;

  const before = rows.slice(0, index);
  return {
    number: rows[index].entry.number,
    orders: before.length,
    units: before.reduce((sum, row) => sum + row.left, 0),
  };
}
