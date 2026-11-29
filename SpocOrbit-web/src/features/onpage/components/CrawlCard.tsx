import type { ReactNode } from 'react';
import { Card } from '../../../components/Card';
import { Alert } from '../../../components/Alert';
import { CircleHelp, type IconComponent } from '../../../components/icons';

interface Props {
  title: string;
  loading: boolean;
  /** Message from a failed request. The panel then reads as "unavailable" instead of showing stale or invented values. */
  error: string | null;
  /** Icon shown before the title. */
  icon?: IconComponent;
  /** Explanatory tooltip shown as an (i) after the title; the text is also available to screen readers. */
  info?: string;
  /** DG-ON-003: lighter text after the title, e.g. "(Extracted from HTML)". */
  subtitle?: string;
  action?: ReactNode;
  className?: string;
  children: ReactNode;
}

/** DG-ON-002: card shell for the Crawl & Discovery panels with the shared loading and unavailable states. */
export function CrawlCard({ title, loading, error, icon: Icon, info, subtitle, action, className, children }: Props) {
  return (
    <Card className={className}>
      <div className="so-onpage__card-head">
        <h3 className="so-card__title mb-0 so-crawl__title">
          {Icon && <Icon size={18} className="so-crawl__title-icon" />}
          <span>
            {title}
            {subtitle && <span className="so-pf__subtitle"> ({subtitle})</span>}
          </span>
          {info && (
            <span className="so-crawl__info" title={info}>
              <CircleHelp size={15} />
              <span className="visually-hidden">{info}</span>
            </span>
          )}
        </h3>
        {action}
      </div>
      {loading ? (
        <div className="so-skeleton so-crawl__skeleton" role="status" aria-label={`Loading ${title}`} />
      ) : error ? (
        <Alert variant="error">{title} is unavailable. {error}</Alert>
      ) : (
        children
      )}
    </Card>
  );
}
