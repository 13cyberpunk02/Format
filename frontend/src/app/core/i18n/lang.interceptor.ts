import { HttpInterceptorFn } from '@angular/common/http';
import { lang } from './i18n';

/** Сервисам - язык интерфейса: на нём они пишут сообщения об ошибках. */
export const langInterceptor: HttpInterceptorFn = (request, next) =>
  request.url.startsWith('/api/') ? next(request.clone({ setHeaders: { 'Accept-Language': lang() } })) : next(request);
