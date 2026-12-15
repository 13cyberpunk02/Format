import { ChangeDetectionStrategy, Component, computed, inject, output, signal } from '@angular/core';
import { FormField, form, minLength, required, submit } from '@angular/forms/signals';
import { TuiButton, TuiError, TuiIcon, TuiInput, TuiLabel, TuiNotification, TuiTextfield } from '@taiga-ui/core';
import { TuiButtonLoading, TuiPassword } from '@taiga-ui/kit';
import { TuiForm } from '@taiga-ui/layout';
import { problemMessage } from '../../core/api/problem';
import { AuthService } from '../../core/auth/auth.service';
import { fieldMessage, t } from '../../core/i18n/i18n';

@Component({
  selector: 'app-change-password-form',
  imports: [
    FormField,
    TuiButton,
    TuiButtonLoading,
    TuiError,
    TuiIcon,
    TuiInput,
    TuiLabel,
    TuiNotification,
    TuiTextfield,
    TuiPassword,
    TuiForm,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    form {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }

    form > * {
      flex-shrink: 0;
    }

    .hint {
      display: block;
      margin-block-start: 0.25rem;
      font: var(--tui-typography-body-xs);
      color: var(--tui-text-secondary);
    }
  `,
  template: `
    <form tuiForm="m" novalidate (submit.prevent)="onSubmit()">
      @let current = passwordForm.currentPassword();
      <div>
        <tui-textfield>
          <label tuiLabel for="password-current">{{ t().profile.current }}</label>
          <input id="password-current" tuiInput type="password" autocomplete="current-password" [formField]="passwordForm.currentPassword" />
          <tui-icon tuiPassword />
        </tui-textfield>
        <tui-error [error]="current.touched() && current.invalid() ? fieldMessage(current.errors()[0]?.message) : null" />
      </div>

      @let next = passwordForm.newPassword();
      <div>
        <tui-textfield>
          <label tuiLabel for="password-next">{{ t().profile.next }}</label>
          <input id="password-next" tuiInput type="password" autocomplete="new-password" [formField]="passwordForm.newPassword" />
          <tui-icon tuiPassword />
        </tui-textfield>
        @if (next.touched() && next.invalid()) {
          <tui-error [error]="fieldMessage(next.errors()[0]?.message)" />
        } @else {
          <span class="hint">{{ t().profile.nextHint }}</span>
        }
      </div>

      <div>
        <tui-textfield>
          <label tuiLabel for="password-confirm">{{ t().profile.confirm }}</label>
          <input id="password-confirm" tuiInput type="password" autocomplete="new-password" [formField]="passwordForm.confirm" />
          <tui-icon tuiPassword />
        </tui-textfield>
        <tui-error [error]="mismatch() ? t().profile.mismatch : null" />
      </div>

      @if (error(); as message) {
        <div tuiNotification appearance="negative" size="s" role="alert">{{ message }}</div>
      }

      <footer>
        <button tuiButton type="submit" [loading]="busy()">{{ t().profile.submit }}</button>
      </footer>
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

  protected async onSubmit(): Promise<void> {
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
