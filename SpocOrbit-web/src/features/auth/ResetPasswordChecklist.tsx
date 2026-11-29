import { evaluatePassword } from './passwordPolicy';
import { RESET_CHECKLIST } from './resetPasswordContent';
import { Check } from '../../components/icons';

/**
 * FE-AUTH-RP-001 §6.5: the design's 4-row checklist over the 5 shared policy rules (row 2 = upper AND lower).
 * The new-password input points at `id` via aria-describedby; met / not met is also given as text.
 */
export function ResetPasswordChecklist({ id, password }: { id: string; password: string }) {
  const met = new Set(evaluatePassword(password).filter((r) => r.met).map((r) => r.id));

  return (
    <ul className="so-reset-checklist" id={id} aria-label="Password requirements">
      {RESET_CHECKLIST.map((row) => {
        const ok = row.rules.every((rule) => met.has(rule));
        return (
          <li key={row.label} className={`so-reset-checklist__item${ok ? ' so-reset-checklist__item--met' : ''}`} data-met={ok}>
            <span className="so-reset-checklist__mark" aria-hidden="true">
              <Check size={13} strokeWidth={3} />
            </span>
            <span>{row.label}</span>
            <span className="visually-hidden">{ok ? ' (met)' : ' (not met)'}</span>
          </li>
        );
      })}
    </ul>
  );
}
