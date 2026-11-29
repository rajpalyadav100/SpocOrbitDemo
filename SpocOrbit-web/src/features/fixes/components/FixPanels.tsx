import { useState } from 'react';
import { CopyButton } from '../../accessibility/components';
import type { FixRecommendation, FixReference, ReviewRequirement } from '../../../types/fixes';
import { FIX_COPY, otherElements } from '../copy';
import { formatMetadata } from '../lib/metadata';
import { isAllowedReferenceUrl } from '../lib/links';
import { bandIcon, confidenceLabel, presentationView, reviewLabel } from '../lib/presentation';

// FE-FIX-001: small presentational pieces of the guided fix page. Chips carry text and an icon, never colour alone.

export function ConfidenceChip({ band }: { band: string }) {
  return (
    <span className={`so-badge so-confidence so-confidence--${band.toLowerCase()}`}>
      <span aria-hidden="true">{bandIcon(band)} </span>{band} confidence
    </span>
  );
}

export function ReviewChip({ requirement }: { requirement: ReviewRequirement | string }) {
  if (requirement === 'None') return null;
  return (
    <span className="so-badge so-status so-status--review">
      <span aria-hidden="true">{requirement === 'Required' ? '▲' : 'ℹ'} </span>{reviewLabel(requirement)}
    </span>
  );
}

/** Not dismissible. `role="note"` (not alert) so it is not re-announced on every render; the h3 makes it findable. */
export function ManualReviewWarning({ fix }: { fix: FixRecommendation }) {
  const requirement = fix.reviewRequirement ?? 'None';
  if (requirement === 'None') return null;
  const required = requirement === 'Required';
  return (
    <div className={`so-fix-banner so-fix-banner--${required ? 'warning' : 'caution'}`} role="note">
      <h3 className="so-fix-banner__title">
        <span aria-hidden="true">{required ? '▲ ' : 'ℹ '}</span>
        {required ? FIX_COPY.reviewRequiredTitle : FIX_COPY.reviewRecommendedTitle}
      </h3>
      {fix.reviewWarning && <p className="mb-1">{fix.reviewWarning}</p>}
      {(fix.reviewReasons ?? []).length > 0 && (
        <ul className="so-list mb-0">
          {(fix.reviewReasons ?? []).map((r) => <li key={r.code}>{r.text}</li>)}
        </ul>
      )}
    </div>
  );
}

export function ConfidencePanel({ fix }: { fix: FixRecommendation }) {
  const [open, setOpen] = useState(false);
  const view = presentationView(fix.presentation ?? 'ReviewBeforeUse');
  const factors = fix.confidenceFactors ?? [];
  return (
    <div className={`so-fix-panel so-fix-panel--${view.tone}`}>
      <div className="so-fix__head">
        <strong>{view.label}</strong>
        {fix.confidenceBand && fix.confidenceScore != null && (
          <span className={`so-badge so-confidence so-confidence--${fix.confidenceBand.toLowerCase()}`}>
            <span aria-hidden="true">{bandIcon(fix.confidenceBand)} </span>{confidenceLabel(fix.confidenceBand, fix.confidenceScore)}
          </span>
        )}
      </div>
      {factors.length > 0 && (
        <>
          <button type="button" className="so-fix-link" aria-expanded={open} onClick={() => setOpen((v) => !v)}>
            Why this confidence?
          </button>
          {open && (
            <ul className="so-list so-small">
              {factors.map((f) => (
                <li key={f.code}><strong>{f.effect > 0 ? `+${f.effect}` : f.effect}</strong> {f.text}</li>
              ))}
            </ul>
          )}
        </>
      )}
      <ManualReviewWarning fix={fix} />
    </div>
  );
}

export function FixSteps({ steps }: { steps: string[] }) {
  if (steps.length === 0) return null;
  return <ol className="so-fix-steps">{steps.map((s, i) => <li key={i}>{s}</li>)}</ol>;
}

export function BeforeAfterFacts({ templateKey, meta }: { templateKey?: string | null; meta?: Record<string, unknown> | null }) {
  const facts = formatMetadata(templateKey, meta);
  if (facts.length === 0) return null;
  return (
    <dl className="so-fix-facts">
      {facts.map((f) => (
        <div key={f.term}>
          <dt className="so-text-muted so-small">{f.term}</dt>
          <dd>
            {f.swatches?.map((hex) => (
              <span key={hex} className="so-fix-swatch" style={{ background: hex }} aria-hidden="true" />
            ))}
            {f.value}
          </dd>
        </div>
      ))}
    </dl>
  );
}

export function OtherElementsList({ count, selectors }: { count: number; selectors: string[] }) {
  if (count <= 0) return null;
  return (
    <div className="so-fix-other">
      <p className="mb-1">{otherElements(count)}</p>
      <ul className="so-a11y-plainlist">
        {selectors.map((s) => (
          <li key={s}>
            <code className="so-a11y-selector">{s}</code>
            <CopyButton text={s} label="Copy selector" done="Selector copied" />
          </li>
        ))}
      </ul>
    </div>
  );
}

/** Only allowlisted hosts are rendered. */
export function FixReferences({ references }: { references: FixReference[] }) {
  const safe = references.filter((r) => isAllowedReferenceUrl(r.url));
  if (safe.length === 0) return null;
  return (
    <ul className="so-list">
      {safe.map((r) => (
        <li key={r.url}>
          <a className="so-finding__link" href={r.url} target="_blank" rel="noopener noreferrer">
            {r.title}<span className="visually-hidden"> (opens in a new tab)</span>
          </a>
        </li>
      ))}
    </ul>
  );
}
