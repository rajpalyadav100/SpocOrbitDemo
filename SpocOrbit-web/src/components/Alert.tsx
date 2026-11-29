import type { ReactNode } from 'react';

type Variant = 'error' | 'success' | 'info';

/** Inline form-level message (validation summary, success, info). */
export function Alert({ variant = 'info', children }: { variant?: Variant; children: ReactNode }) {
  return (
    <div className={`so-alert so-alert--${variant}`} role={variant === 'error' ? 'alert' : 'status'}>
      {children}
    </div>
  );
}
