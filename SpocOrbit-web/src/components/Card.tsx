import type { ReactNode } from 'react';

/** A neumorphic surface panel. `size="sm"` uses the lighter shadow preset. */
export function Card({ children, size = 'md', className = '' }: { children: ReactNode; size?: 'md' | 'sm'; className?: string }) {
  const base = size === 'sm' ? 'so-card-sm' : 'so-card';
  return <div className={`${base} ${className}`.trim()}>{children}</div>;
}
