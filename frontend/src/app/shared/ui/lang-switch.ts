import { Component } from '@angular/core';
import { LANGUAGES, lang, setLang, t } from '../../core/i18n/i18n';

/** Переключатель языка интерфейса: RU / EN. */
@Component({
  selector: 'app-lang-switch',
  template: `
    <div class="flex gap-0.5 rounded-full border border-line bg-surf-1 p-[3px]" role="group" [attr.aria-label]="t().lang.label">
      @for (option of languages; track option.value) {
        <button
          type="button"
          class="rounded-full px-2.5 py-1.5 text-xs font-medium transition-colors"
          [class]="lang() === option.value ? 'bg-acc text-on-acc' : 'text-ink-5 hover:text-ink'"
          [attr.aria-pressed]="lang() === option.value"
          [attr.lang]="option.value"
          [title]="option.name"
          (click)="setLang(option.value)"
        >
          {{ option.label }}
        </button>
      }
    </div>
  `,
})
export class LangSwitch {
  protected readonly t = t;
  protected readonly lang = lang;
  protected readonly languages = LANGUAGES;
  protected readonly setLang = setLang;
}
