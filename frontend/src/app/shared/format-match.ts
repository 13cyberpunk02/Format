import { FormatInfo } from '../core/api/models';
import { t } from '../core/i18n/i18n';

/** Насколько лист отличается от формата из каталога. */
export interface FormatMatch {
  format: FormatInfo;
  /** Отклонение по короткой и длинной стороне, мм. Плюс - лист больше формата. */
  deltaShort: number;
  deltaLong: number;
}

/**
 * Ближайший формат каталога к листу заданного размера. Ориентация не важна.
 * Правило то же, что на сервере: минимальная сумма отклонений по двум сторонам.
 */
export function nearestFormat(
  widthMm: number,
  heightMm: number,
  formats: readonly FormatInfo[],
): FormatMatch | null {
  const shortSide = Math.min(widthMm, heightMm);
  const longSide = Math.max(widthMm, heightMm);

  let best: FormatMatch | null = null;
  let bestDistance = Infinity;

  for (const format of formats) {
    const deltaShort = shortSide - format.shortSide;
    const deltaLong = longSide - format.longSide;
    const distance = Math.abs(deltaShort) + Math.abs(deltaLong);

    if (distance < bestDistance) {
      bestDistance = distance;
      best = { format, deltaShort, deltaLong };
    }
  }

  return best;
}

/** +6 → «+6 мм», -3.4 → «−3 мм», 0.2 → «0 мм» */
export function formatDelta(deltaMm: number): string {
  const rounded = Math.round(deltaMm);
  const mm = t().units.mm;
  if (rounded === 0) return `0 ${mm}`;
  return `${rounded > 0 ? '+' : '−'}${Math.abs(rounded)} ${mm}`;
}

/** Меньше этого отличие от формата не считаем: погрешность экспорта в PDF. */
const SNAP_MM = 2;

/**
 * На сколько миллиметров лист больше своего формата (по худшей из сторон). 0 - не больше.
 * Важно для A4 и A3: офисный принтер печатает 1:1 на листе формата, и лишнее не напечатается.
 */
export function overflowMm(widthMm: number, heightMm: number, format: FormatInfo): number {
  const excess = Math.max(
    Math.min(widthMm, heightMm) - format.shortSide,
    Math.max(widthMm, heightMm) - format.longSide,
  );
  return excess > SNAP_MM ? Math.round(excess) : 0;
}
