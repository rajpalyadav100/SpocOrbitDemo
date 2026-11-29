import { useEffect, useState } from 'react';
import { CircleCheck, CircleX, Info, TriangleAlert } from './icons';

// FE-ON-002: minimal toast. A module-level list (no React Context in this repo) rendered by one <ToastRegion/>.
// The region is an aria-live "status" so screen readers hear each message once.

export type ToastVariant = 'success' | 'info' | 'warning' | 'error';
interface ToastItem { id: number; message: string; variant?: ToastVariant }
const VARIANT_ICON = { success: CircleCheck, info: Info, warning: TriangleAlert, error: CircleX };

let items: ToastItem[] = [];
let nextId = 1;
const listeners = new Set<(list: ToastItem[]) => void>();
const emit = () => listeners.forEach((l) => l(items));

export function showToast(message: string, ttlMs = 6000, variant?: ToastVariant): void {
  const id = nextId++;
  items = [...items, { id, message, variant }];
  emit();
  setTimeout(() => dismissToast(id), ttlMs);
}

export function dismissToast(id: number): void {
  items = items.filter((t) => t.id !== id);
  emit();
}

export function ToastRegion() {
  const [list, setList] = useState<ToastItem[]>(items);
  useEffect(() => {
    listeners.add(setList);
    return () => {
      listeners.delete(setList);
    };
  }, []);
  return (
    <div className="so-toasts" role="status" aria-live="polite">
      {list.map((t) => {
        const Icon = t.variant ? VARIANT_ICON[t.variant] : null;
        return (
        <div key={t.id} className={`so-toast${t.variant ? ` so-toast--${t.variant}` : ''}`}>
          {Icon && <Icon size={20} aria-hidden="true" />}
          <span>{t.message}</span>
          <button type="button" className="so-toast__close" onClick={() => dismissToast(t.id)} aria-label="Dismiss message">×</button>
        </div>
        );
      })}
    </div>
  );
}
