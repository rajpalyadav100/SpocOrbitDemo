import type { ReactNode } from 'react';
import { Calendar, Check, Mail, TriangleAlert } from '../../components/icons';
import type { AccountStatus } from '../../types';
import { ACCOUNT_STATUS_LABELS, VERIFIED_DETAILS as D } from './emailVerifiedContent';

// Approved UI format, e.g. "Nov 21, 2026, 09:42 PM", in the browser's time zone (the app has no user time-zone setting).
const VERIFIED_ON_FORMAT = new Intl.DateTimeFormat('en-US', {
  month: 'short',
  day: 'numeric',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hour12: true,
});

/** Backend verification time in the approved format; missing or unparsable values read as "Not available" (never "now"). */
export function formatVerifiedOn(iso: string | null | undefined): string {
  if (!iso) return D.notAvailable;
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? D.notAvailable : VERIFIED_ON_FORMAT.format(date);
}

/** One column: the icon sits inside <dt> (dt uses display: contents) so the <dl> > <div> > <dt>/<dd> structure stays valid. */
function Item({ icon, iconClass, label, value, valueClass = '' }: {
  icon: ReactNode;
  iconClass: string;
  label: string;
  value: string;
  valueClass?: string;
}) {
  return (
    <div className="so-verified-details__item">
      <dt className="so-verified-details__term">
        <span className={`so-verified-details__icon ${iconClass}`} aria-hidden="true">{icon}</span>
        <span className="so-verified-details__label">{label}</span>
      </dt>
      <dd className={`so-verified-details__value ${valueClass}`.trim()}>{value}</dd>
    </div>
  );
}

interface Props {
  email: string;
  accountStatus?: AccountStatus;
  verifiedAt?: string | null;
}

/**
 * AUTH-002 §5: Verified Email | Account Status | Verified On, separated by vertical dividers (stacked on mobile).
 * Every value comes from the backend profile. Active (green check) only when the backend says `active`.
 */
export function EmailVerifiedDetails({ email, accountStatus, verifiedAt }: Props) {
  const active = accountStatus === 'active';
  const statusLabel = accountStatus ? (ACCOUNT_STATUS_LABELS[accountStatus] ?? accountStatus) : D.notAvailable;
  return (
    <dl className="so-verified-details" aria-label={D.label}>
      <Item
        icon={<Mail size={30} strokeWidth={1.8} />}
        iconClass="so-verified-details__icon--tile"
        label={D.email}
        value={email}
        valueClass="so-verified-details__value--email"
      />
      <Item
        icon={active ? <Check size={24} strokeWidth={3.2} /> : <TriangleAlert size={22} strokeWidth={2.2} />}
        iconClass={active ? 'so-verified-details__icon--active' : 'so-verified-details__icon--warning'}
        label={D.status}
        value={statusLabel}
      />
      <Item
        icon={<Calendar size={42} strokeWidth={1.8} />}
        iconClass="so-verified-details__icon--plain"
        label={D.verifiedOn}
        value={formatVerifiedOn(verifiedAt)}
      />
    </dl>
  );
}
