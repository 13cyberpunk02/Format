import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TuiTable } from '@taiga-ui/addon-table';
import { TuiLoader } from '@taiga-ui/core';
import { TuiBadge } from '@taiga-ui/kit';
import { FormatsService } from '../../core/formats.service';
import { t } from '../../core/i18n/i18n';

/** Правила печати и таблица форматов - содержимое окна «Правила печати». */
@Component({
  selector: 'app-rules',
  imports: [TuiTable, TuiLoader, TuiBadge],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 1.25rem;
    }
    ol {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
      padding: 0;
      margin: 0;
      list-style: none;
      counter-reset: rule;
      font: var(--tui-typography-body-s);
      color: var(--tui-text-secondary);
    }
    li {
      display: flex;
      gap: 0.75rem;
      counter-increment: rule;
    }
    li::before {
      content: counter(rule);
      flex: 0 0 1.5rem;
      block-size: 1.5rem;
      display: grid;
      place-items: center;
      border-radius: 100%;
      background: var(--tui-background-neutral-1);
      color: var(--tui-text-primary);
      font: var(--tui-typography-ui-s);
      font-weight: 700;
    }
    b {
      color: var(--tui-text-primary);
      font-weight: 600;
    }
    table {
      inline-size: 100%;
    }
    .muted {
      color: var(--tui-text-tertiary);
    }
    .error {
      color: var(--tui-text-negative);
    }
  `,
  template: `
    <p class="muted">{{ t().rules.subtitle }}</p>
    <ol>
      @for (rule of t().rules.items; track $index) {
        <li>
          <span>{{ rule[0] }}@if (rule[1]) {<b>{{ rule[1] }}</b>}{{ rule[2] }}</span>
        </li>
      }
    </ol>

    @if (formats.isLoading()) {
      <tui-loader [textContent]="t().rules.loading" />
    } @else if (formats.error()) {
      <p class="error">{{ t().rules.loadFailed }}</p>
    } @else {
      <table tuiTable size="s">
        <thead>
          <tr>
            <th tuiTh>{{ t().rules.format }}</th>
            <th tuiTh>{{ t().rules.size }}</th>
            <th tuiTh>{{ t().rules.where }}</th>
          </tr>
        </thead>
        <tbody tuiTbody>
          @for (format of formats.value() ?? []; track format.name) {
            <tr>
              <td tuiTd [class.muted]="!format.isPrintable"><b>{{ format.name }}</b></td>
              <td tuiTd class="muted">{{ format.shortSide }} × {{ format.longSide }}</td>
              <td tuiTd>
                @if (format.isPrintable) {
                  <span tuiBadge appearance="neutral" size="s">
                    {{ format.printer === 'office' ? t().rules.office : t().rules.plotter }}
                  </span>
                } @else {
                  <span tuiBadge appearance="warning" size="s" [title]="format.reason ?? ''">{{ t().rules.notPrinted }}</span>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
    }
  `,
})
export class Rules {
  protected readonly t = t;
  protected readonly formats = inject(FormatsService).resource;

  constructor() {
    inject(FormatsService).load();
  }
}
