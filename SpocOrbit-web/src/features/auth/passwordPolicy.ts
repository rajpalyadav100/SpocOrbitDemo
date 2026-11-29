// UTH-001 (FE-11): the agreed password policy. Single source for the checklist and form validation.
// The backend (UTH-001-BE) must enforce exactly these rules; this check never replaces server validation.

export interface PasswordRule {
  id: 'length' | 'upper' | 'lower' | 'number' | 'special';
  label: string;
  test: (password: string) => boolean;
}

export const PASSWORD_MIN_LENGTH = 8;

export const PASSWORD_RULES: PasswordRule[] = [
  { id: 'length', label: `Be at least ${PASSWORD_MIN_LENGTH} characters long`, test: (p) => p.length >= PASSWORD_MIN_LENGTH },
  { id: 'upper', label: 'Include at least one uppercase letter (A–Z)', test: (p) => /[A-Z]/.test(p) },
  { id: 'lower', label: 'Include at least one lowercase letter (a–z)', test: (p) => /[a-z]/.test(p) },
  { id: 'number', label: 'Include at least one number (0–9)', test: (p) => /[0-9]/.test(p) },
  { id: 'special', label: 'Include at least one special character (e.g. !@#$%)', test: (p) => /[^A-Za-z0-9]/.test(p) },
];

export interface PasswordRuleResult {
  id: PasswordRule['id'];
  label: string;
  met: boolean;
}

/** Each rule with whether the given password meets it, in display order. */
export function evaluatePassword(password: string): PasswordRuleResult[] {
  return PASSWORD_RULES.map((rule) => ({ id: rule.id, label: rule.label, met: rule.test(password) }));
}

export function meetsPasswordPolicy(password: string): boolean {
  return PASSWORD_RULES.every((rule) => rule.test(password));
}
