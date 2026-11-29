/** Tiny, dependency-free validators shared by the auth forms. */
const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

export const isEmail = (v: string): boolean => EMAIL_RE.test(v.trim());

/** FE-CONTACT-001: optional phone numbers — digits with an optional leading +, spaces, dashes or brackets; 7–15 digits. */
const PHONE_RE = /^\+?[\d\s()-]+$/;
export const isPhone = (v: string): boolean => {
  const value = v.trim();
  const digits = value.replace(/\D/g, '').length;
  return PHONE_RE.test(value) && digits >= 7 && digits <= 15;
};

export type Errors = Record<string, string>;

/** Returns true when the errors object has no entries. */
export const isValid = (errors: Errors): boolean => Object.keys(errors).length === 0;

/** UTH-001: moves focus to the first field (in display order) that has an error. Field ids equal names. */
export function focusFirstError(errors: Errors, order: string[]): void {
  const first = order.find((name) => errors[name]);
  if (first) document.getElementById(first)?.focus();
}
