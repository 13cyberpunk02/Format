import { t } from '../core/i18n/i18n';

/** Обычный ход печати, а не проблема: такие сообщения показываются спокойно, без «плоттер сообщает». */
const ROUTINE = new Set([
  'agent-waiting',
  'agent-sending',
  'plotter-busy',
  'plotter-finishing',
  'job-printing',
  'job-spooling',
  'job-queued',
  'job-incoming',
]);

export function isRoutineMessage(message: string): boolean {
  return ROUTINE.has(message.trim());
}

/** Самые частые сообщения CUPS и принтеров - на языке интерфейса. Незнакомые остаются как есть. */
export function translateCupsMessage(message: string): string {
  const messages = t().cups;
  return message
    .split(',')
    .map((part) => {
      // «media-empty-error», «Media Empty» → «media-empty»
      const key = part.trim().toLowerCase().replace(/\s+/g, '-').replace(/-(error|warning|report)$/, '');
      return messages[key] ?? part.trim();
    })
    .join(', ');
}
