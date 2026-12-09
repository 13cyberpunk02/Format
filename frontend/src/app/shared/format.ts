import { locale, t } from '../core/i18n/i18n';

export { plural } from '../core/i18n/ru';

/** Форматы чисел и дат - по одному на локаль, создаются при первом обращении. */
const formats = new Map<string, Intl.NumberFormat | Intl.DateTimeFormat>();

function cached<T extends Intl.NumberFormat | Intl.DateTimeFormat>(key: string, create: (locale: string) => T): T {
  const id = `${key}:${locale()}`;
  let format = formats.get(id) as T | undefined;
  if (!format) {
    format = create(locale());
    formats.set(id, format);
  }
  return format;
}

const numberFormat = () => cached('number', (l) => new Intl.NumberFormat(l, { maximumFractionDigits: 1 }));

/** 12 979 364 → «12,4 МБ» */
export function formatBytes(bytes: number): string {
  const units = t().units;
  return bytes < 1024 * 1024
    ? `${numberFormat().format(bytes / 1024)} ${units.kb}`
    : `${numberFormat().format(bytes / 1024 / 1024)} ${units.mb}`;
}

/** 4321 → «4,32 м» */
export function formatMeters(millimeters: number): string {
  const format = cached('meters', (l) => new Intl.NumberFormat(l, { minimumFractionDigits: 2, maximumFractionDigits: 2 }));
  return `${format.format(millimeters / 1000)} ${t().units.m}`;
}

/** 1001 → «ПЧ-1001» */
export function orderLabel(number: number): string {
  return t().orderLabel(number);
}

/** «29 сент., 14:05» - в часовом поясе пользователя */
export function formatDateTime(iso: string): string {
  const format = cached(
    'dateTime',
    (l) => new Intl.DateTimeFormat(l, { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }),
  );
  return format.format(new Date(iso));
}
