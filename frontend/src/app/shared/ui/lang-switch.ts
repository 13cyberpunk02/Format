import { ChangeDetectionStrategy, Component, computed, signal } from '@angular/core';
import { TuiButton, TuiDataList, TuiDropdown } from '@taiga-ui/core';
import { TuiChevron } from '@taiga-ui/kit';
import { LANGUAGES, Lang, lang, setLang, t } from '../../core/i18n/i18n';

/** Язык интерфейса: кнопка с текущим языком и меню выбора. */
@Component({
  selector: 'app-lang-switch',
  imports: [TuiButton, TuiChevron, TuiDataList, TuiDropdown],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      tuiButton
      tuiChevron
      type="button"
      size="s"
      appearance="flat-grayscale"
      [attr.aria-label]="t().lang.label"
      [tuiDropdown]="menu"
      [(tuiDropdownOpen)]="open"
    >
      {{ current().label }}
    </button>
    <ng-template #menu>
      <tui-data-list size="s">
        @for (option of languages; track option.value) {
          <button tuiOption type="button" [attr.lang]="option.value" (click)="pick(option.value)">
            {{ option.name }}
          </button>
        }
      </tui-data-list>
    </ng-template>
  `,
})
export class LangSwitch {
  protected readonly t = t;
  protected readonly languages = LANGUAGES;
  protected readonly open = signal(false);
  protected readonly current = computed(() => LANGUAGES.find((l) => l.value === lang()) ?? LANGUAGES[0]);

  protected pick(value: Lang): void {
    setLang(value);
    this.open.set(false);
  }
}
