import { FormatInfo } from '../core/api/models';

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
  if (rounded === 0) return '0 мм';
  return `${rounded > 0 ? '+' : '−'}${Math.abs(rounded)} мм`;
}
