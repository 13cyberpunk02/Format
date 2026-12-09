import { describe, expect, it, afterEach } from 'vitest';
import { formatMeters, orderLabel } from '../../shared/format';
import { lang, locale, setLang, t } from './i18n';

describe('язык интерфейса', () => {
  afterEach(() => setLang('ru'));

  it('по умолчанию русский', () => {
    expect(lang()).toBe('ru');
    expect(t().nav.home).toBe('Главная');
    expect(locale()).toBe('ru-RU');
  });

  it('склонения по правилам каждого языка', () => {
    expect([1, 2, 5, 11, 21, 22].map((n) => t().count.sheets(n))).toEqual([
      '1 лист', '2 листа', '5 листов', '11 листов', '21 лист', '22 листа',
    ]);

    setLang('en');
    expect([1, 2, 21].map((n) => t().count.sheets(n))).toEqual(['1 sheet', '2 sheets', '21 sheets']);
  });

  it('переключение меняет тексты, форматы и запоминается', () => {
    setLang('en');

    expect(t().nav.home).toBe('Home');
    expect(orderLabel(1001)).toBe('PJ-1001');
    expect(formatMeters(4321)).toBe('4.32 m');
    expect(document.documentElement.lang).toBe('en');
    expect(localStorage.getItem('format-lang')).toBe('en');

    setLang('ru');
    expect(formatMeters(4321)).toBe('4,32 м');
  });
});
