import { JobStatus, Order, OrderStatus } from '../../core/api/models';
import { t } from '../../core/i18n/i18n';
export { translateCupsMessage } from '../../shared/cups-messages';

export const ACTIVE_STATUSES: OrderStatus[] = ['Queued', 'Processing', 'Printing'];

export function isActive(status: OrderStatus): boolean {
  return ACTIVE_STATUSES.includes(status);
}

export const JOB_STATUS_ICONS: Record<JobStatus, string> = {
  Pending: 'clock',
  Completed: 'check',
  Failed: 'triangle-exclamation',
  Cancelled: 'ban',
  Replaced: 'rotate-right',
};

export type StepState = 'done' | 'now' | 'next' | 'failed' | 'cancelled';

export interface TimelineStep {
  label: string;
  time: string | null;
  state: StepState;
  note?: string | null;
}

/** Ход выполнения заказа - из статуса и отметок времени. */
export function buildTimeline(order: Order): TimelineStep[] {
  const { status } = order;
  const text = t().timeline;
  const somethingPrinted = order.jobs.some((job) => job.status === 'Completed');

  const steps: TimelineStep[] = [
    { label: text.created, time: order.createdAt, state: 'done' },
    {
      label:
        status === 'Queued' ? text.waiting : status === 'Processing' ? text.composing : text.sent,
      time: order.startedAt,
      state: status === 'Queued' || status === 'Processing' ? 'now' : order.startedAt ? 'done' : 'next',
    },
    {
      label: text.printing,
      time: null,
      state: status === 'Printing' ? 'now' : status === 'Completed' || somethingPrinted ? 'done' : 'next',
    },
  ];

  switch (status) {
    case 'Completed':
      steps.push({ label: text.printed, time: order.completedAt, state: 'done' });
      break;
    case 'Failed':
      steps.push({ label: text.failed, time: order.completedAt, state: 'failed', note: order.error });
      break;
    case 'Cancelled':
      steps.push({ label: text.cancelled, time: order.completedAt, state: 'cancelled' });
      break;
    default:
      steps.push({ label: text.printed, time: null, state: 'next' });
  }

  return steps;
}
