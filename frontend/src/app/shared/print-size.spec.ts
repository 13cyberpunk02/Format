import { FormatInfo } from '../core/api/models';
import {
  customSizeError,
  formatScale,
  printScale,
  printSizeName,
  printSizePrinter,
  printSizeRequest,
  samePrintSize, drawingFormatLabel } from './print-size';

const format = (name: string, shortSide: number, longSide: number, printer: 'plotter' | 'office'): FormatInfo => ({
  name,
  shortSide,
  longSide,
  printer,
  isPrintable: true,
  reason: null,
});

const formats = new Map(
  [format('A4', 210, 297, 'office'), format('A3', 297, 420, 'office'), format('A1', 594, 841, 'plotter')].map(
    (f) => [f.name, f],
  ),
);

describe('printSizeName', () => {
  it('names custom size with short side first, like the server', () => {
    expect(printSizeName({ widthMm: 900, heightMm: 600 })).toBe('600×900');
    expect(printSizeName({ format: 'A3' })).toBe('A3');
  });
});

describe('samePrintSize', () => {
  it('treats custom sizes of either orientation as the same', () => {
    expect(samePrintSize({ widthMm: 900, heightMm: 600 }, { widthMm: 600, heightMm: 900 })).toBe(true);
    expect(samePrintSize(null, null)).toBe(true);
    expect(samePrintSize(null, { format: 'A3' })).toBe(false);
  });
});

describe('printSizePrinter', () => {
  it('sends A4 and A3 to the office printer and custom size to the plotter', () => {
    expect(printSizePrinter({ format: 'A3' }, formats)).toBe('office');
    expect(printSizePrinter({ format: 'A1' }, formats)).toBe('plotter');
    expect(printSizePrinter({ widthMm: 210, heightMm: 297 }, formats)).toBe('plotter');
  });
});

describe('printScale', () => {
  it('fits A1 into A3 at about half size', () => {
    expect(printScale({ format: 'A3' }, 841, 594, formats)).toBeCloseTo(420 / 841, 6);
    expect(formatScale(420 / 841)).toBe('50 %');
  });

  it('shows 1:1 when the size does not change', () => {
    expect(formatScale(printScale({ format: 'A1' }, 594, 841, formats)!)).toBe('1:1');
  });

  it('is unknown for a format missing from the catalog', () => {
    expect(printScale({ format: 'A0' }, 594, 841, formats)).toBeNull();
  });
});

describe('printSizeRequest', () => {
  it('sends nothing for auto and the right fields otherwise', () => {
    expect(printSizeRequest(null)).toEqual({});
    expect(printSizeRequest(undefined)).toEqual({});
    expect(printSizeRequest({ format: 'A3' })).toEqual({ printFormat: 'A3' });
    expect(printSizeRequest({ widthMm: 600, heightMm: 900 })).toEqual({ printWidthMm: 600, printHeightMm: 900 });
  });
});

describe('customSizeError', () => {
  it('accepts a size that fits the roll', () => {
    expect(customSizeError(908, 1500, 908)).toBeNull();
  });

  it('rejects missing, tiny, too wide and too long sizes', () => {
    expect(customSizeError(NaN, 600, 908)).not.toBeNull();
    expect(customSizeError(40, 600, 908)).not.toBeNull();
    expect(customSizeError(950, 1200, 908)).not.toBeNull();
    expect(customSizeError(600, 6000, 908)).not.toBeNull();
  });
});

describe('drawingFormatLabel', () => {
  it('shows a catalog format as is and a non-standard size in millimetres', () => {
    expect(drawingFormatLabel({ format: 'A1', isStandard: true })).toBe('A1');
    expect(drawingFormatLabel({ format: '913×1200', isStandard: false })).toMatch(/^913×1200 /);
  });
});
