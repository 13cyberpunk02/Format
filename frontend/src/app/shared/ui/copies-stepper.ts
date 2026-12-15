import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TuiButton } from '@taiga-ui/core';
import { t } from '../../core/i18n/i18n';

export const MIN_COPIES = 1;
export const MAX_COPIES = 100;

@Component({
  selector: 'app-copies-stepper',
  imports: [TuiButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 0.125rem;
      padding: 0.125rem;
      border-radius: 100rem;
      background: var(--tui-background-neutral-1);
    }

    .value {
      min-inline-size: 1.75rem;
      text-align: center;
      font: var(--tui-typography-body-s);
      font-weight: 600;
      font-variant-numeric: tabular-nums;
    }
  `,
  template: `
    <button
      tuiIconButton
      type="button"
      size="xs"
      appearance="flat"
      iconStart="@tui.minus"
      [style.border-radius.rem]="100"
      [disabled]="(value() ?? min) <= min"
      (click)="step(-1)"
    >
      {{ t().copies.less }}
    </button>
    <span class="value" aria-live="polite">{{ value() ?? '-' }}</span>
    <button
      tuiIconButton
      type="button"
      size="xs"
      appearance="flat"
      iconStart="@tui.plus"
      [style.border-radius.rem]="100"
      [disabled]="(value() ?? 0) >= max"
      (click)="step(1)"
    >
      {{ t().copies.more }}
    </button>
  `,
})
export class CopiesStepper {
  protected readonly t = t;
  /** null - у группы листов разное количество копий. */
  readonly value = input.required<number | null>();
  readonly valueChange = output<number>();

  protected readonly min = MIN_COPIES;
  protected readonly max = MAX_COPIES;

  protected step(delta: number): void {
    const next = (this.value() ?? MIN_COPIES) + delta;
    this.valueChange.emit(Math.min(MAX_COPIES, Math.max(MIN_COPIES, next)));
  }
}
