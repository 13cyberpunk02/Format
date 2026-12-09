import { Component, computed, inject, output, signal } from '@angular/core';
import { FormField, form, minLength, required, submit } from '@angular/forms/signals';
import { problemMessage } from '../../core/api/problem';
import { AuthService } from '../../core/auth/auth.service';
import {Revealable} from '../../shared/ui/revealable';
import {FaIconComponent} from '@fortawesome/angular-fontawesome';
import { fieldMessage, t } from '../../core/i18n/i18n';

@Component({
  selector: 'app-change-password-form',
  imports: [FormField, Revealable, FaIconComponent],
  template: `
    <form class="flex flex-col gap-3" novalidate (submit)="onSubmit($event)">
      @let current = passwordForm.currentPassword();
      <label class="flex flex-col gap-1.5">
        <span class="flex items-center gap-1.5 text-meta text-ink-5">
          <fa-icon class="icon" icon="key" />
          {{ t().profile.current }}
        </span>
        <input
          class="field"
          type="password"
          autocomplete="current-password"
          [formField]="passwordForm.currentPassword"
          [attr.aria-invalid]="current.touched() && current.invalid()"
        />
        @if (current.touched() && current.invalid()) {
          <span class="text-xs text-warn">{{ fieldMessage(current.errors()[0]?.message) }}</span>
        }
      </label>

      @let next = passwordForm.newPassword();
      <label class="flex flex-col gap-1.5">
        <span class="text-meta text-ink-5">{{ t().profile.next }}</span>
        <div class="relative">
          <input
            #nextInput="revealable"
            appRevealable
            class="field pr-11"
            autocomplete="new-password"
            [formField]="passwordForm.newPassword"
            [attr.aria-invalid]="next.touched() && next.invalid()"
          />
          <button
            type="button"
            class="absolute inset-y-0 right-0 grid w-11 place-items-center text-ink-6 hover:text-ink"
            [attr.aria-label]="nextInput.visible() ? t().common.hidePassword : t().common.showPassword"
            [attr.aria-pressed]="nextInput.visible()"
            (click)="nextInput.toggle()"
          >
            <fa-icon [icon]="nextInput.visible() ? 'eye-slash' : 'eye'" />
          </button>
        </div>
        @if (next.touched() && next.invalid()) {
          <span class="text-xs text-warn">{{ fieldMessage(next.errors()[0]?.message) }}</span>
        } @else {
          <span class="text-xs text-ink-6">{{ t().profile.nextHint }}</span>
        }
      </label>

      <label class="flex flex-col gap-1.5">
        <span class="text-meta text-ink-5">{{ t().profile.confirm }}</span>
        <div class="relative">
          <input
            #confirmInput="revealable"
            appRevealable
            class="field pr-11"
            autocomplete="new-password"
            [formField]="passwordForm.confirm"
            [attr.aria-invalid]="mismatch()"
          />
          <button
            type="button"
            class="absolute inset-y-0 right-0 grid w-11 place-items-center text-ink-6 hover:text-ink"
            [attr.aria-label]="confirmInput.visible() ? t().common.hidePassword : t().common.showPassword"
            [attr.aria-pressed]="confirmInput.visible()"
            (click)="confirmInput.toggle()"
          >
            <fa-icon [icon]="confirmInput.visible() ? 'eye-slash' : 'eye'" />
          </button>
        </div>

        @if (mismatch()) {
          <span class="text-xs text-warn">{{ t().profile.mismatch }}</span>
        }
      </label>

      @if (error(); as message) {
        <span class="text-xs text-warn" role="alert">{{ message }}</span>
      }

      <button type="submit" class="btn-primary" [disabled]="busy()">
        {{ busy() ? t().common.saving : t().profile.submit }}
      </button>
    </form>
  `,
})
export class ChangePasswordForm {
  readonly changed = output<void>();

  private readonly auth = inject(AuthService);

  protected readonly model = signal({ currentPassword: '', newPassword: '', confirm: '' });

  protected readonly passwordForm = form(this.model, (path) => {
    required(path.currentPassword, { message: 'currentRequired' });
    required(path.newPassword, { message: 'nextRequired' });
    required(path.confirm, { message: 'confirmRequired' });
    minLength(path.newPassword, 8, { message: 'passwordShort' });
  });

  /** Повтор показываем как ошибку, только когда в нём уже что-то введено. */
  protected readonly mismatch = computed(() => {
    const { newPassword, confirm } = this.model();
    return confirm.length > 0 && confirm !== newPassword;
  });

  protected readonly t = t;
  protected readonly fieldMessage = fieldMessage;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    this.error.set(null);

    await submit(this.passwordForm, async () => {
      const { currentPassword, newPassword, confirm } = this.model();
      if (confirm !== newPassword) {
        this.error.set(t().profile.repeatExactly);
        return undefined;
      }

      this.busy.set(true);
      try {
        await this.auth.changePassword(currentPassword, newPassword);
        this.changed.emit();
      } catch (error) {
        this.error.set(problemMessage(error, t().profile.failed));
      } finally {
        this.busy.set(false);
      }
      return undefined;
    });
  }
}
