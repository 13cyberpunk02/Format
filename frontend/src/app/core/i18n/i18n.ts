import { computed, signal } from '@angular/core';
import { en } from './en';
import { Messages, ru } from './ru';

/**
 * Язык интерфейса. Переключается на лету: тексты берутся из словаря t(), а t() - сигнал, поэтому
 * шаблоны и вычисления, которые его читают, обновляются сами.
 *
 * В шаблоне: {{ t().nav.home }}, с параметром: {{ t().count.sheets(3) }}.
 * В коде вне компонентов - так же, через импорт t.
 */
export type Lang = 'ru' | 'en';

export const LANGUAGES: readonly { value: Lang; label: string; name: string }[] = [
  { value: 'ru', label: 'RU', name: 'Русский' },
  { value: 'en', label: 'EN', name: 'English' },
];

const STORAGE_KEY = 'format-lang';

function savedLang(): Lang {
  try {
    const saved = localStorage.getItem(STORAGE_KEY);
    if (saved === 'ru' || saved === 'en') return saved;
  } catch {
    // хранилище недоступно - по умолчанию русский
  }
  return 'ru';
}

export const lang = signal<Lang>(savedLang());

/** Словарь текущего языка. */
export const t = computed<Messages>(() => (lang() === 'en' ? en : ru));

/** Локаль для дат и чисел. */
export const locale = computed(() => (lang() === 'en' ? 'en-GB' : 'ru-RU'));

export function setLang(value: Lang): void {
  lang.set(value);
  document.documentElement.lang = value;
  try {
    localStorage.setItem(STORAGE_KEY, value);
  } catch {
    // не запомнится - не страшно
  }
}

document.documentElement.lang = lang();

/**
 * Текст ошибки поля формы. В правилах форм вместо текста стоит ключ из раздела fields
 * ({ message: 'emailRequired' }) - так сообщение меняется вместе с языком.
 */
export function fieldMessage(key: string | undefined): string {
  if (!key) return '';
  return (t().fields as Record<string, string>)[key] ?? key;
}
