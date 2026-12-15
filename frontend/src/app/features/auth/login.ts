import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TuiButton, TuiError, TuiIcon, TuiInput, TuiNotification, TuiTitle } from '@taiga-ui/core';
import { TuiButtonLoading, TuiPassword } from '@taiga-ui/kit';
import { TuiCardLarge, TuiForm, TuiHeader } from '@taiga-ui/layout';
import { ThemeSwitch } from '../../shared/ui/theme-switch';
import { LangSwitch } from '../../shared/ui/lang-switch';
import {AuthService} from '../../core/auth/auth.service';
import {Router} from '@angular/router';
import {email, form, FormField, required, submit} from '@angular/forms/signals';
import {problemMessage} from '../../core/api/problem';
import { t } from '../../core/i18n/i18n';

@Component({
  selector: 'app-login',
  imports: [
    FormField,
    RouterLink,
    ThemeSwitch,
    LangSwitch,
    TuiButton,
    TuiButtonLoading,
    TuiError,
    TuiIcon,
    TuiInput,
    TuiNotification,
    TuiTitle,
    TuiPassword,
    TuiCardLarge,
    TuiForm,
    TuiHeader,
  ],
  templateUrl: './login.html',
  styleUrl: './login.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** Куда вернуться после входа - приходит из ?returnUrl= */
  readonly returnUrl = input<string>();

  protected readonly model = signal({ email: '', password: '' });

  protected readonly loginForm = form(this.model, (path) => {
    required(path.email);
    email(path.email);
    required(path.password);
  });

  protected readonly t = t;

  /** Текст ошибки поля - по её виду, на языке интерфейса. */
  protected fieldError(kind: string | undefined, password = false): string {
    const text = t().login;
    if (password) return text.passwordRequired;
    return kind === 'email' ? text.emailInvalid : text.emailRequired;
  }

  protected readonly busy = signal(false);
  protected readonly serverError = signal<string | null>(null);

  protected async onSubmit(): Promise<void> {
    this.serverError.set(null);

    await submit(this.loginForm, async () => {
      this.busy.set(true);
      try {
        const { email, password } = this.model();
        await this.auth.login(email, password);
        await this.router.navigateByUrl(this.safeReturnUrl());
      } catch (error) {
        this.serverError.set(problemMessage(error, t().login.failed));
      } finally {
        this.busy.set(false);
      }
      return undefined;
    });
  }

  /** Только адреса внутри приложения - чтобы ссылкой ?returnUrl= нельзя было увести на чужой сайт. */
  private safeReturnUrl(): string {
    const url = this.returnUrl();
    return url && url.startsWith('/') && !url.startsWith('//') ? url : '/';
  }
}
