import {
  ApplicationConfig,
  computed,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { authInterceptor } from './core/auth/auth.interceptor';
import { AuthService } from './core/auth/auth.service';
import { langInterceptor } from './core/i18n/lang.interceptor';
import { provideTaiga } from '@taiga-ui/core';
import { TUI_ENGLISH_LANGUAGE, TUI_LANGUAGE, TUI_RUSSIAN_LANGUAGE } from '@taiga-ui/i18n';
import { lang } from './core/i18n/i18n';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withInterceptors([langInterceptor, authInterceptor])),

    // Иконки - один раз при запуске, дальше по имени в любом шаблоне

    // До первого экрана пробуем восстановить сессию по cookie
    provideAppInitializer(() => inject(AuthService).refresh()),
    provideTaiga(),
    // Тексты самих компонентов Taiga (кнопки календаря, «Закрыть» и т.п.) - на языке интерфейса
    { provide: TUI_LANGUAGE, useValue: computed(() => (lang() === 'en' ? TUI_ENGLISH_LANGUAGE : TUI_RUSSIAN_LANGUAGE)) },
  ],
};
