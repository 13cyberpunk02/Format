import { FormatInfo } from '../core/api/models';
import { formatDelta, nearestFormat, overflowMm } from './format-match';

const format = (name: string, shortSide: number, longSide: number): FormatInfo => ({
  name,
  shortSide,
  longSide,
  printer: 'plotter',
  isPrintable: true,
  reason: null,
});

const catalog = [format('A2', 420, 594), format('A1', 594, 841), format('A0', 841, 1189)];

describe('nearestFormat', () => {
  it('finds the closest format and signed deviation', () => {
    const match = nearestFormat(600, 850, catalog)!;

    expect(match.format.name).toBe('A1');
    expect(match.deltaShort).toBe(6);
    expect(match.deltaLong).toBe(9);
  });

  it('ignores orientation', () => {
    const match = nearestFormat(841, 594, catalog)!;

    expect(match.format.name).toBe('A1');
    expect(match.deltaShort).toBe(0);
    expect(match.deltaLong).toBe(0);
  });

  it('reports negative deviation when the sheet is smaller', () => {
    const match = nearestFormat(400, 580, catalog)!;

    expect(match.format.name).toBe('A2');
    expect(match.deltaShort).toBe(-20);
    expect(match.deltaLong).toBe(-14);
  });

  it('returns null for an empty catalog', () => {
    expect(nearestFormat(210, 297, [])).toBeNull();
  });
});

describe('formatDelta', () => {
  it('formats signed millimetres', () => {
    expect(formatDelta(6)).toBe('+6 мм');
    expect(formatDelta(-3.4)).toBe('−3 мм');
    expect(formatDelta(0.2)).toBe('0 мм');
  });
});

describe('overflowMm', () => {
  const a4 = format('A4', 210, 297);

  it('reports how far the sheet sticks out of its format', () => {
    expect(overflowMm(222, 305, a4)).toBe(12);
    expect(overflowMm(305, 222, a4)).toBe(12);
  });

  it('is zero for an exact or smaller sheet and for export noise', () => {
    expect(overflowMm(210, 297, a4)).toBe(0);
    expect(overflowMm(200, 290, a4)).toBe(0);
    expect(overflowMm(210.4, 298.5, a4)).toBe(0);
  });
});
