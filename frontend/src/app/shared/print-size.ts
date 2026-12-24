import { FormatInfo, PrintItemRequest } from '../core/api/models';
import { t } from '../core/i18n/i18n';

/**
 * Размер печати, выбранный вручную вместо определённого по листу: формат из каталога или свой размер.
 * Чертёж вписывается в него целиком с сохранением пропорций. null - «авто», размер листа.
 */
export type PrintSize = { format: string } | { widthMm: number; heightMm: number };

/** Ограничения своего размера - те же, что проверяет сервер. */
export const CUSTOM_MIN_MM = 50;
export const CUSTOM_MAX_LENGTH_MM = 5000;

export function isCustom(size: PrintSize): size is { widthMm: number; heightMm: number } {
  return 'widthMm' in size;
}

/** «A3» или «600×900» - короткая сторона первой, как называет сервер. */
export function printSizeName(size: PrintSize): string {
  if (!isCustom(size)) return size.format;
  const [short, long] = sides(size.widthMm, size.heightMm);
  return `${Math.round(short)}×${Math.round(long)}`;
}

export function samePrintSize(a: PrintSize | null, b: PrintSize | null): boolean {
  return (a === null && b === null) || (a !== null && b !== null && printSizeName(a) === printSizeName(b));
}

/** Стороны размера печати, мм: короткая и длинная. Неизвестный формат - null. */
export function printSizeSides(size: PrintSize, formats: ReadonlyMap<string, FormatInfo>): [number, number] | null {
  if (isCustom(size)) return sides(size.widthMm, size.heightMm);
  const format = formats.get(size.format);
  return format ? [format.shortSide, format.longSide] : null;
}

/** Куда уйдёт лист: A4 и A3 - на принтер, остальное, в том числе свой размер, - на плоттер. */
export function printSizePrinter(
  size: PrintSize,
  formats: ReadonlyMap<string, FormatInfo>,
): 'office' | 'plotter' | undefined {
  return isCustom(size) ? 'plotter' : formats.get(size.format)?.printer;
}

/** Во сколько раз изменится чертёж: 0,5 - вдвое меньше. */
export function printScale(
  size: PrintSize,
  widthMm: number,
  heightMm: number,
  formats: ReadonlyMap<string, FormatInfo>,
): number | null {
  const target = printSizeSides(size, formats);
  if (!target) return null;
  const [short, long] = sides(widthMm, heightMm);
  return Math.min(target[0] / short, target[1] / long);
}

/** «50 %», «1:1» для масштаба, неотличимого от исходного. */
export function formatScale(scale: number): string {
  const percent = Math.round(scale * 100);
  return percent === 100 ? '1:1' : `${percent} %`;
}

/** Поля запроса к сервису печати. */
export function printSizeRequest(
  size: PrintSize | null | undefined,
): Pick<PrintItemRequest, 'printFormat' | 'printWidthMm' | 'printHeightMm'> {
  if (!size) return {};
  return isCustom(size) ? { printWidthMm: size.widthMm, printHeightMm: size.heightMm } : { printFormat: size.format };
}

/** Ошибка своего размера для пользователя или null, если размер подходит. */
export function customSizeError(widthMm: number, heightMm: number, printableWidthMm: number): string | null {
  if (!Number.isFinite(widthMm) || !Number.isFinite(heightMm)) return t().printSize.needBoth;
  const [short, long] = sides(widthMm, heightMm);
  if (short < CUSTOM_MIN_MM) return t().printSize.tooSmall(CUSTOM_MIN_MM);
  if (short > printableWidthMm) return t().printSize.tooWide(Math.round(printableWidthMm));
  if (long > CUSTOM_MAX_LENGTH_MM) return t().printSize.tooLong(CUSTOM_MAX_LENGTH_MM);
  return null;
}

/** Подпись формата листа: «A1» или «913×1200 мм» для нестандартного. */
export function drawingFormatLabel(drawing: { format: string; isStandard: boolean }): string {
  return drawing.isStandard ? drawing.format : `${drawing.format} ${t().units.mm}`;
}

function sides(a: number, b: number): [number, number] {
  return a <= b ? [a, b] : [b, a];
}
