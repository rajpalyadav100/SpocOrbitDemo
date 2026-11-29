import { useId, type ReactNode } from 'react';
import { CONTACT_CONFIG } from '../contact/contactConfig';

interface Props {
  className: string;
  noteClassName: string;
  note: string;
  children: ReactNode;
}

/**
 * FE-HELP-001: action for the approved demo-booking destination (same source as the Contact page). With no booking URL
 * configured it renders disabled with an explanatory note, never a guessed link.
 */
export function DemoLink({ className, noteClassName, note, children }: Props) {
  const noteId = useId();
  const url = CONTACT_CONFIG.bookingUrl;
  if (url) {
    return (
      <a href={url} target="_blank" rel="noopener noreferrer" className={className}>
        {children}
      </a>
    );
  }
  return (
    <>
      <button type="button" className={className} disabled aria-describedby={noteId}>
        {children}
      </button>
      <span id={noteId} className={noteClassName}>{note}</span>
    </>
  );
}
