import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TuiBadge, TuiStatus } from '@taiga-ui/kit';
import { OrderStatus } from '../../core/api/models';
import { t } from '../../core/i18n/i18n';

/** Цвет статуса заказа - из палитры Taiga */
const APPEARANCE: Record<OrderStatus, string> = {
  Queued: 'neutral',
  Processing: 'info',
  Printing: 'info',
  Completed: 'positive',
  Failed: 'negative',
  Cancelled: 'neutral',
};

@Component({
  selector: 'app-status-chip',
  imports: [TuiBadge, TuiStatus],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span tuiBadge tuiStatus size="m" [appearance]="appearance[status()]">{{ t().orderStatus[status()] }}</span>
  `,
})
export class StatusChip {
  readonly status = input.required<OrderStatus>();
  protected readonly appearance = APPEARANCE;
  protected readonly t = t;
}
