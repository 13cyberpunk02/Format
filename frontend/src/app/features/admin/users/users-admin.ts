import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TuiTable } from '@taiga-ui/addon-table';
import { TuiButton, TuiCell, TuiDialog, TuiHint, TuiInput, TuiNotification, TuiNotificationService, TuiTextfield, TuiTitle } from '@taiga-ui/core';
import { TuiAvatar, TuiBadge, TuiButtonLoading, TuiSkeleton, TuiStatus } from '@taiga-ui/kit';
import { TuiCardLarge } from '@taiga-ui/layout';
import { AccountStatus } from '../../../core/api/models';
import { AdminUser } from '../../../core/api/models';
import { problemMessage } from '../../../core/api/problem';
import { UsersApi } from '../../../core/api/users.api';
import { AuthService } from '../../../core/auth/auth.service';
import { PageHeader } from '../../../core/page-header';
import { formatDateTime } from '../../../shared/format';
import { CreatedUser, UserCreateForm } from './user-create-form';
import { UserEditForm } from './user-edit-form';
import { t } from '../../../core/i18n/i18n';

interface Notice {
  text: string;
  password?: string;
}

@Component({
  selector: 'app-users-admin',
  imports: [
    UserCreateForm,
    UserEditForm,
    TuiTable,
    TuiButton,
    TuiButtonLoading,
    TuiCell,
    TuiDialog,
    TuiHint,
    TuiInput,
    TuiNotification,
    TuiTextfield,
    TuiTitle,
    TuiAvatar,
    TuiBadge,
    TuiSkeleton,
    TuiStatus,
    TuiCardLarge,
  ],
  templateUrl: './users-admin.html',
  styleUrl: './users-admin.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UsersAdmin {
  private readonly api = inject(UsersApi);
  private readonly auth = inject(AuthService);

  private readonly toasts = inject(TuiNotificationService);

  protected readonly statusAppearance: Record<AccountStatus, string> = {
    Active: 'positive',
    Disabled: 'negative',
    PendingActivation: 'warning',
  };
  protected readonly skeletonRows = [0, 1, 2];

  protected readonly users = httpResource<AdminUser[]>(() => '/api/auth/users');

  protected readonly query = signal('');
  protected readonly filtered = computed(() => {
    const all = this.users.hasValue() ? this.users.value() : [];
    const query = this.query().trim().toLowerCase();
    return query
      ? all.filter((u) => `${u.displayName} ${u.email} ${u.department}`.toLowerCase().includes(query))
      : all;
  });

  protected readonly currentUserId = computed(() => this.auth.user()?.id);

  protected readonly createOpen = signal(false);
  protected readonly editOpen = signal(false);
  protected readonly editing = signal<AdminUser | null>(null);

  protected readonly notice = signal<Notice | null>(null);
  protected readonly rowError = signal<string | null>(null);
  protected readonly busyId = signal<string | null>(null);

  protected readonly t = t;
  protected readonly formatDateTime = formatDateTime;

  constructor() {
    inject(PageHeader).set(() => t().nav.admin, () => t().nav.users);
  }

  protected openCreate(): void {
    this.notice.set(null);
    this.createOpen.set(true);
  }

  protected openEdit(user: AdminUser): void {
    this.notice.set(null);
    this.editing.set(user);
    this.editOpen.set(true);
  }

  protected onCreated({ user, password }: CreatedUser): void {
    this.createOpen.set(false);
    this.users.reload();
    this.notice.set({ text: t().users.created(user.displayName, user.email), password });
  }

  protected onSaved(user: AdminUser, passwordChanged: string | null): void {
    this.editOpen.set(false);
    this.users.reload();
    this.notice.set(
      passwordChanged
        ? { text: t().users.savedWithPassword(user.displayName), password: passwordChanged }
        : { text: t().users.saved(user.displayName) },
    );
  }

  protected async toggleBlocked(user: AdminUser): Promise<void> {
    this.busyId.set(user.id);
    this.rowError.set(null);
    try {
      await this.api.update(user.id, { status: user.status === 'Disabled' ? 'Active' : 'Disabled' });
      this.users.reload();
    } catch (error) {
      this.rowError.set(problemMessage(error, t().users.statusFailed));
    } finally {
      this.busyId.set(null);
    }
  }

  /** «Иванов Иван» → «ИИ» */
  protected initials(name: string): string {
    return name
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((word) => word[0].toUpperCase())
      .join('');
  }

  protected async copy(text: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(text);
      this.toasts.open(t().users.copied, { appearance: 'positive' }).subscribe();
    } catch {
      // буфер обмена недоступен (например, не HTTPS) - пароль и так виден на экране
    }
  }
}
