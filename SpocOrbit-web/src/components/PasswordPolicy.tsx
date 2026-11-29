import { evaluatePassword } from '../features/auth/passwordPolicy';
import { Check, Circle } from './icons';

/**
 * UTH-001 (FE-11): live password-policy checklist shared by Reset Password and Change Password.
 * The new-password input references `id` via aria-describedby; met/not-met is also given as text,
 * so colour is never the only signal.
 */
export function PasswordPolicy({ id, password }: { id: string; password: string }) {
  const results = evaluatePassword(password);

  return (
    <div className="so-password-policy" id={id}>
      <p className="so-password-policy__title">Password must:</p>
      <ul className="so-password-policy__list">
        {results.map((rule) => (
          <li
            key={rule.id}
            className={`so-password-policy__item${rule.met ? ' so-password-policy__item--met' : ''}`}
            data-met={rule.met}
          >
            {rule.met ? <Check size={14} /> : <Circle size={14} />}
            <span>{rule.label}</span>
            <span className="visually-hidden">{rule.met ? ' (met)' : ' (not met)'}</span>
          </li>
        ))}
      </ul>
    </div>
  );
}
