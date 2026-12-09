import { t } from '../core/i18n/i18n';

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
