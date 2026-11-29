import type { ButtonHTMLAttributes } from 'react';

type Variant = 'default' | 'primary' | 'danger';

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant;
}

const variantClass: Record<Variant, string> = {
  default: 'so-btn',
  primary: 'so-btn so-btn-primary',
  danger: 'so-btn so-btn-danger',
};

/** Neumorphic button so pages don't repeat class strings. */
export function Button({ variant = 'default', className = '', ...rest }: ButtonProps) {
  return <button className={`btn ${variantClass[variant]} ${className}`.trim()} {...rest} />;
}
