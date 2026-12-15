import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { TuiButton, TuiCell, TuiError, TuiHint, TuiIcon, TuiInput, TuiLabel, TuiNotification, TuiTextfield, TuiTitle } from '@taiga-ui/core';
import { TuiAvatar, TuiButtonLoading, TuiSegmented } from '@taiga-ui/kit';
import { TuiForm } from '@taiga-ui/layout';
import { FormField, disabled, form, required, submit } from '@angular/forms/signals';
import { AccountStatus, AdminUser } from '../../../core/api/models';
import { problemMessage } from '../../../core/api/problem';
import { UsersApi } from '../../../core/api/users.api';
import { UserRole } from '../../../core/auth/auth.models';
import { generatePassword } from '../../../shared/password';
import { fieldMessage, t } from '../../../core/i18n/i18n';

@Component({
  selector: 'app-user-edit-form',
  imports: [
    FormField,
    TuiButton,
    TuiButtonLoading,
    TuiCell,
    TuiError,
    TuiHint,
    TuiIcon,
    TuiInput,
    TuiLabel,
    TuiNotification,
    TuiTextfield,
    TuiTitle,
    TuiAvatar,
    TuiSegmented,
    TuiForm,
  ],
  templateUrl: './user-edit-form.html',
  styleUrl: './user-form.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UserEditForm {
  readonly user = input.required<AdminUser>();
  /** Администратор редактирует самого себя: роль и статус менять нельзя. */
  readonly isSelf = input(false);

  readonly saved = output<{ passwordChanged: string | null }>();
  readonly cancelled = output<void>();

  private readonly api = inject(UsersApi);

  /** Модель формы - копия данных пользователя, которую можно менять. */
  protected readonly model = linkedSignal(() => ({
    displayName: this.user().displayName,
    department: this.user().department,
    role: this.user().role as UserRole,
    status: this.user().status as AccountStatus,
    newPassword: '',
  }));

  protected readonly userForm = form(this.model, (path) => {
    required(path.displayName, { message: 'nameRequired' });
    required(path.department, { message: 'departmentRequired' });

    // Свою роль и статус администратор менять не может
    disabled(path.role, { when: () => this.isSelf() });
    disabled(path.status, { when: () => this.isSelf() });
  });

  protected readonly passwordError = computed(() => {
    const password = this.model().newPassword;
    return password.length > 0 && password.length < 8 ? t().fields.passwordShort : null;
  });

  protected readonly t = t;
  protected readonly fieldMessage = fieldMessage;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly statuses: { value: AccountStatus; label: () => string }[] = [
    { value: 'Active', label: () => t().users.statusActive },
    { value: 'Disabled', label: () => t().users.statusDisabled },
    { value: 'PendingActivation', label: () => t().users.statusPending },
  ];

  protected readonly statusIndex = computed(() => this.statuses.findIndex((s) => s.value === this.model().status));

  protected setRole(role: UserRole): void {
    if (!this.isSelf()) this.model.update((model) => ({ ...model, role }));
  }

  protected setStatus(status: AccountStatus): void {
    if (!this.isSelf()) this.model.update((model) => ({ ...model, status }));
  }

  protected setPassword(newPassword: string): void {
    this.model.update((model) => ({ ...model, newPassword }));
  }

  protected generate(): void {
    this.model.update((model) => ({ ...model, newPassword: generatePassword() }));
  }

  protected async onSubmit(): Promise<void> {
    this.error.set(null);

    await submit(this.userForm, async () => {
      if (this.passwordError()) return undefined;

      this.busy.set(true);
      try {
        const { displayName, department, role, status, newPassword } = this.model();

        await this.api.update(
          this.user().id,
          this.isSelf() ? { displayName, department } : { displayName, department, role, status },
        );

        if (newPassword) {
          await this.api.setPassword(this.user().id, newPassword);
        }

        this.saved.emit({ passwordChanged: newPassword || null });
      } catch (error) {
        this.error.set(problemMessage(error, t().users.saveFailed));
      } finally {
        this.busy.set(false);
      }
      return undefined;
    });
  }
}
