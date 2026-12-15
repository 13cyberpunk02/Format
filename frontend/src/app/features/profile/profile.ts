import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TuiButton, TuiCell, TuiDialogService, TuiIcon, TuiLink, TuiLoader, TuiNotification, TuiTitle } from '@taiga-ui/core';
import { TUI_CONFIRM, TuiAvatar, TuiBadge, TuiButtonLoading, TuiConfirmData } from '@taiga-ui/kit';
import { TuiCardLarge, TuiHeader } from '@taiga-ui/layout';
import { firstValueFrom } from 'rxjs';
import { problemMessage } from '../../core/api/problem';
import { CurrentUser } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';
import { PageHeader } from '../../core/page-header';
import { t } from '../../core/i18n/i18n';
import { ChangePasswordForm } from './change-password-form';

@Component({
  selector: 'app-profile',
  imports: [
    ChangePasswordForm,
    TuiButton,
    TuiButtonLoading,
    TuiCell,
    TuiIcon,
    TuiLink,
    TuiLoader,
    TuiNotification,
    TuiTitle,
    TuiAvatar,
    TuiBadge,
    TuiCardLarge,
    TuiHeader,
  ],
  templateUrl: './profile.html',
  styleUrl: './profile.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Profile {
  private readonly auth = inject(AuthService);
  private readonly dialogs = inject(TuiDialogService);

  /** Свежие данные из базы, а не снимок из токена. */
  protected readonly me = httpResource<CurrentUser>(() => '/api/auth/me');

  protected readonly initials = computed(() =>
    (this.me.hasValue() ? this.me.value().displayName : '')
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((word) => word[0].toUpperCase())
      .join(''),
  );

  protected readonly t = t;

  protected readonly passwordChanged = signal(false);
  protected readonly logoutBusy = signal(false);
  protected readonly logoutError = signal<string | null>(null);

  constructor() {
    inject(PageHeader).set(() => t().profile.crumb, () => t().profile.title);
  }

  protected async confirmLogoutAll(): Promise<void> {
    const data: TuiConfirmData = {
      content: t().profile.sessionsHint,
      yes: t().profile.yesEverywhere,
      no: t().common.cancel,
      appearance: 'primary-destructive',
    };
    const confirmed = await firstValueFrom(
      this.dialogs.open<boolean>(TUI_CONFIRM, { label: t().profile.logoutAll, size: 's', data }),
      { defaultValue: false },
    );
    if (confirmed) await this.logoutEverywhere();
  }

  private async logoutEverywhere(): Promise<void> {
    this.logoutBusy.set(true);
    this.logoutError.set(null);
    try {
      await this.auth.logoutEverywhere();
    } catch (error) {
      this.logoutError.set(problemMessage(error, t().profile.logoutFailed));
      this.logoutBusy.set(false);
    }
  }
}
