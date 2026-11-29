import type { ReactNode } from 'react';

interface PageHeaderProps {
  title: string;
  /** Small label above the title (e.g. a ticket code or section name). */
  eyebrow?: string;
  description?: string;
  /** Optional right-aligned actions (buttons, filters). */
  actions?: ReactNode;
  /** Optional decorative icon shown in a tile to the left of the title. */
  icon?: ReactNode;
}

/** Consistent page title block used at the top of every screen. */
export function PageHeader({ title, eyebrow, description, actions, icon }: PageHeaderProps) {
  const text = (
    <div className="so-page-header__text">
      {eyebrow ? <span className="so-pill">{eyebrow}</span> : null}
      <h2 className="so-page-header__title">{title}</h2>
      {description ? <p className="so-page-header__desc">{description}</p> : null}
    </div>
  );
  return (
    <div className="so-page-header">
      {icon ? (
        <div className="so-page-header__main">
          <span className="so-page-header__icon" aria-hidden="true">{icon}</span>
          {text}
        </div>
      ) : text}
      {actions ? <div className="so-page-header__actions">{actions}</div> : null}
    </div>
  );
}
