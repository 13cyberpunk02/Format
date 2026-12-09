import { HttpErrorResponse } from '@angular/common/http';
import { t } from '../i18n/i18n';

/** Ошибка в формате Problem Details - так отвечают все наши сервисы. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
}

/**
 * Понятный текст ошибки для пользователя. Тексты от сервисов уже на языке интерфейса:
 * язык уходит им в заголовке Accept-Language.
 */
export function problemMessage(error: unknown, fallback?: string): string {
  const text = t().problem;
  fallback ??= text.generic;

  if (!(error instanceof HttpErrorResponse)) {
    return fallback;
  }

  if (error.status === 0) {
    return text.offline;
  }

  if (error.status === 429) {
    return text.tooMany;
  }

  const problem = error.error as ProblemDetails | null;
  if (problem?.title) {
    return problem.detail ? `${problem.title} ${problem.detail}` : problem.title;
  }

  if (error.status >= 500) {
    return text.unavailable;
  }

  return fallback;
}
