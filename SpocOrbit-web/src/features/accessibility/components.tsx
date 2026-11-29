import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '../../components/Button';
import { A11Y_COPY } from './copy';
import { isAllowedGuidanceUrl, isSafeExternalPageUrl } from './lib/format';
import { accessibilityPath } from './lib/filters';
import type { A11yFindingDetail } from '../../types/a11y';

// DG-A11Y-001: small shared pieces for the accessibility screens.

export function sevClass(sev: string): string {
  return `so-badge so-sev so-sev--${sev.toLowerCase()}`;
}

/** Server-owned disclaimer, shown verbatim; falls back to the bundled text, never to nothing. */
export function A11yDisclaimer({ text, footer = false }: { text?: string | null; footer?: boolean }) {
  return (
    <div
      className={footer ? 'so-a11y-disclaimer so-a11y-disclaimer--footer so-small' : 'so-a11y-disclaimer'}
      data-testid="a11y-disclaimer"
    >
      <span aria-hidden="true" className="so-a11y-disclaimer__icon">ⓘ</span>
      <p className="mb-0">{text || A11Y_COPY.disclaimerFallback}</p>
    </div>
  );
}

export function ReviewTypeChip({ reviewType }: { reviewType: string }) {
  if (reviewType !== 'NeedsReview') return null;
  return <span className="so-badge so-status so-status--review">Needs review</span>;
}

/** Copies text and announces the result in a polite live region. Never puts the text anywhere else. */
export function CopyButton({ text, label, done }: { text: string; label: string; done: string }) {
  const [message, setMessage] = useState('');
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(text);
      setMessage(done);
    } catch {
      setMessage('Copy failed');
    }
    setTimeout(() => setMessage(''), 2000);
  };
  return (
    <>
      <Button type="button" className="so-a11y-copy" onClick={copy}>{label}</Button>
      <span className="visually-hidden" role="status" aria-live="polite">{message}</span>
    </>
  );
}

/** Customer HTML is rendered as escaped text only — never as markup. */
export function CodeSnippet({ html }: { html: string }) {
  const long = html.length > 300 || html.split('\n').length > 6;
  const [expanded, setExpanded] = useState(false);
  return (
    <div className="so-a11y-snippet">
      <pre
        className={`so-a11y-snippet__pre${long && !expanded ? ' so-a11y-snippet__pre--clamped' : ''}`}
        tabIndex={0}
        aria-label="HTML snippet"
      >
        <code>{html}</code>
      </pre>
      <div className="so-a11y-snippet__actions">
        {long && (
          <Button type="button" onClick={() => setExpanded((v) => !v)} aria-expanded={expanded}>
            {expanded ? 'Show less' : 'Show more'}
          </Button>
        )}
        <CopyButton text={html} label="Copy HTML" done="HTML copied" />
      </div>
    </div>
  );
}

/** Customer page URL: a link only when http(s); otherwise plain text. */
export function PageUrl({ url, short }: { url: string; short?: string }) {
  const text = short ?? url;
  if (!isSafeExternalPageUrl(url)) return <span title={url}>{text}</span>;
  return (
    <a className="so-finding__link" href={url} target="_blank" rel="noopener noreferrer" title={url}>
      {text}<span className="visually-hidden"> {url} (opens in a new tab)</span>
    </a>
  );
}

export function FixGuidanceLinks({ guidance, fixCenterHref }: { guidance: A11yFindingDetail['guidance']; fixCenterHref: string }) {
  const helpOk = isAllowedGuidanceUrl(guidance.helpUrl);
  const wcagLinks = guidance.wcagLinks.filter((l) => isAllowedGuidanceUrl(l.url));
  // Rejected links are not rendered; report the fact without the URL content.
  if (!helpOk && guidance.helpUrl) console.warn('a11y: guidance link rejected by allowlist');
  if (wcagLinks.length < guidance.wcagLinks.length) console.warn('a11y: WCAG link rejected by allowlist');
  return (
    <ul className="so-list so-a11y-guidance">
      {helpOk && (
        <li>
          <a className="so-finding__link" href={guidance.helpUrl!} target="_blank" rel="noopener noreferrer">
            {A11Y_COPY.howToFix}<span className="visually-hidden"> (opens in a new tab)</span>
          </a>
        </li>
      )}
      {wcagLinks.map((l) => (
        <li key={l.url}>
          <a className="so-finding__link" href={l.url} target="_blank" rel="noopener noreferrer">
            Understanding {l.criterion} {l.title}<span className="visually-hidden"> (opens in a new tab)</span>
          </a>
        </li>
      ))}
      {guidance.fixCenterAvailable && (
        <li><Link className="so-finding__link" to={fixCenterHref}>Open in Fix Center</Link></li>
      )}
    </ul>
  );
}

export function A11yBreadcrumb({ websiteId, websiteName, trail }: { websiteId: string; websiteName?: string; trail?: { to?: string; label: string }[] }) {
  return (
    <nav aria-label="Breadcrumb" className="so-a11y-crumbs so-small">
      <ol>
        <li><Link to="/websites">Websites</Link></li>
        <li><Link to={accessibilityPath(websiteId)}>{websiteName ?? 'Website'}</Link></li>
        {(trail ?? []).map((t) => (
          <li key={t.label} aria-current={t.to ? undefined : 'page'}>{t.to ? <Link to={t.to}>{t.label}</Link> : t.label}</li>
        ))}
      </ol>
    </nav>
  );
}
