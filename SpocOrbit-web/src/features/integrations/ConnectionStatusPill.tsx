import { Link, type To } from 'react-router-dom';
import { Check, Plus } from '../../components/icons';

interface Props {
  /** Integration name, appended (visually hidden) so every action has a unique accessible name. */
  name: string;
  /**
   * `connected` only when an integration-status source confirms an active connection. No such source exists for the
   * public page yet (FE-INT-001 notes), so every card renders `connect` today.
   */
  status: 'connect' | 'connected';
  to: To;
  /** Router state forwarded with the link (e.g. the login return path). */
  state?: unknown;
}

/** FE-INT-001 §4: the card's connection indicator — lavender "+ Connect" link, or green "✓ Connected" label. */
export function ConnectionStatusPill({ name, status, to, state }: Props) {
  if (status === 'connected') {
    return (
      <span className="so-int-pill so-int-pill--connected">
        <Check size={14} aria-hidden="true" /> Connected<span className="visually-hidden"> to {name}</span>
      </span>
    );
  }
  return (
    <Link to={to} state={state} className="so-int-pill so-int-pill--connect">
      <Plus size={14} aria-hidden="true" /> Connect<span className="visually-hidden"> {name}</span>
    </Link>
  );
}
