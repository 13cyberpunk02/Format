import { AccountStatus } from '../../../core/api/models';
import { UserRole } from '../../../core/auth/auth.models';

export const ROLE_ICONS: Record<UserRole, string> = {
  User: 'user',
  Admin: 'user-shield',
};

export const ACCOUNT_STATUS_ICONS: Record<AccountStatus, string> = {
  PendingActivation: 'hourglass-half',
  Active: 'circle-check',
  Disabled: 'lock',
};
