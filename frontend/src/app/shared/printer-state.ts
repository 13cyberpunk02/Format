import { PrinterState } from '../core/api/models';
import { t } from '../core/i18n/i18n';

/** «готов», «печатает»… - на языке интерфейса */
export function printerStateLabel(state: PrinterState): string {
  return t().printer.state[state];
}

export function isPrinterProblem(state: PrinterState): boolean {
  return state === 'Stopped' || state === 'NotAccepting' || state === 'Unavailable';
}

/** Цвет состояния принтера - appearance Taiga */
export function printerAppearance(state: PrinterState): string {
  if (isPrinterProblem(state)) return 'negative';
  return state === 'Printing' ? 'info' : 'positive';
}

/** Свиток - рулонный плоттер, принтер - МФУ. */
export function printerKindIcon(key: 'plotter' | 'office'): string {
  return key === 'plotter' ? '@tui.scroll-text' : '@tui.printer';
}
