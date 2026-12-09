import { PrinterState } from '../core/api/models';
import { t } from '../core/i18n/i18n';

/** «готов», «печатает»… - на языке интерфейса */
export function printerStateLabel(state: PrinterState): string {
  return t().printer.state[state];
}

export function isPrinterProblem(state: PrinterState): boolean {
  return state === 'Stopped' || state === 'NotAccepting' || state === 'Unavailable';
}

export const PRINTER_STATE_ICONS: Record<PrinterState, string> = {
  Idle: 'circle-check',
  Printing: 'print',
  Stopped: 'triangle-exclamation',
  NotAccepting: 'ban',
  Unavailable: 'link-slash',
};

/** Свиток - рулонный плоттер, принтер - МФУ. */
export function printerKindIcon(key: 'plotter' | 'office'): string {
  return key === 'plotter' ? 'scroll' : 'print';
}
