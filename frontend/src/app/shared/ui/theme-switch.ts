import { Component, inject } from '@angular/core';
import { Theme, ThemeService } from '../../core/theme.service';
import {FaIconComponent} from '@fortawesome/angular-fontawesome';
import { t } from '../../core/i18n/i18n';

@Component({
  selector: 'app-theme-switch',
  template: `
    <div class="flex gap-0.5 rounded-full border border-line bg-surf-1 p-[3px]" role="group"
         [attr.aria-label]="t().theme.label">
      @for (option of options; track option.value) {
        <button
          type="button"
          class="rounded-full px-3 py-1.5 text-xs font-medium transition-colors"
          [class]="themeService.theme() === option.value ? 'bg-acc text-on-acc' : 'text-ink-5 hover:text-ink'"
          [attr.aria-pressed]="themeService.theme() === option.value"
          (click)="themeService.set(option.value)"
        >
          <span class="flex items-center gap-1.5">
            <fa-icon class="icon" [icon]="option.icon"/>
            {{ option.label() }}
          </span>
        </button>
      }
    </div>
  `,
  imports: [
    FaIconComponent
  ]
})
export class ThemeSwitch {
  protected readonly themeService = inject(ThemeService);

  protected readonly t = t;

  protected readonly options: { value: Theme; label: () => string; icon: string }[] = [
    { value: 'dark', label: () => t().theme.dark, icon: 'moon' },
    { value: 'light', label: () => t().theme.light, icon: 'sun' },
  ];
}
