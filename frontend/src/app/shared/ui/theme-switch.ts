import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TUI_DARK_MODE, TuiButton, TuiHint } from '@taiga-ui/core';
import { t } from '../../core/i18n/i18n';

/** Светлая / тёмная тема. Выбор хранит сама Taiga UI. */
@Component({
  selector: 'app-theme-switch',
  imports: [TuiButton, TuiHint],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      tuiIconButton
      type="button"
      size="s"
      [appearance]="appearance"
      [iconStart]="dark() ? '@tui.sun' : '@tui.moon'"
      [tuiHint]="label()"
      (click)="dark.set(!dark())"
    >
      {{ label() }}
    </button>
  `,
})
export class ThemeSwitch {
  protected readonly dark = inject(TUI_DARK_MODE);
  protected readonly appearance = 'flat-grayscale';

  protected label(): string {
    return this.dark() ? t().theme.light : t().theme.dark;
  }
}
