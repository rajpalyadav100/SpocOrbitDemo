import { useEffect, useRef, useState } from 'react';
import { Button } from '../../../components/Button';
import { recordFixCopy } from '../../../api/fixesApi';
import type { FixCodeExample, FixPlaceholder, FixPresentation } from '../../../types/fixes';
import type { ProblemSource } from '../../../types/problems';
import { CopyButton } from '../../accessibility/components';
import { copiedWithPlaceholders, FIX_COPY } from '../copy';
import { copyText, markCode, showBidi } from '../lib/code';
import { LANGUAGE_LABELS, presentationView } from '../lib/presentation';

// FE-FIX-001: code is text. Highlights are React elements built from tokens — there is no HTML string anywhere here,
// and `copyText` always receives the original `after` string.

const MAX_LINES = 24;
const WRAP_KEY = 'spocorbit.fix.wrap';

function readWrap(): boolean {
  try { return window.localStorage.getItem(WRAP_KEY) === '1'; } catch { return false; }
}
function saveWrap(on: boolean): void {
  try { window.localStorage.setItem(WRAP_KEY, on ? '1' : '0'); } catch { /* convenience only */ }
}

export function PlaceholderList({ placeholders }: { placeholders: FixPlaceholder[] }) {
  if (placeholders.length === 0) return null;
  return (
    <ul className="so-list so-small so-fixcode__placeholders" aria-label="Placeholders to replace">
      {placeholders.map((p) => (
        <li key={p.token}><code>{showBidi(p.token)}</code> — {p.hint}</li>
      ))}
    </ul>
  );
}

function CodeView({ label, code, index, wrap, placeholders, diffAgainst }: {
  label: string; code: string; index: number; wrap: boolean; placeholders?: FixPlaceholder[]; diffAgainst?: string | null;
}) {
  const [expanded, setExpanded] = useState(false);
  const long = code.split('\n').length > MAX_LINES;
  const segments = markCode(code, placeholders ?? [], diffAgainst);
  return (
    <div className="so-fixcode__view">
      <div className="so-fixcode__label">{label}</div>
      <div
        className={`so-fixcode__scroll${long && !expanded ? ' so-fixcode__scroll--clamped' : ''}`}
        role="region"
        tabIndex={0}
        aria-label={`${label} — code for element ${index + 1}`}
      >
        <pre className={wrap ? 'so-fixcode__pre so-fixcode__pre--wrap' : 'so-fixcode__pre'}>
          <code>
            {segments.map((s, i) => {
              const text = showBidi(s.text);
              if (!s.placeholder && !s.changed) return <span key={i}>{text}</span>;
              return (
                <mark key={i} className={`${s.placeholder ? 'so-fix-ph' : ''} ${s.changed ? 'so-fix-changed' : ''}`.trim()}>
                  {text}
                  {s.placeholder && <span className="visually-hidden"> (placeholder)</span>}
                  {s.changed && !s.placeholder && <span className="visually-hidden"> (changed)</span>}
                </mark>
              );
            })}
          </code>
        </pre>
      </div>
      {long && (
        <Button type="button" onClick={() => setExpanded((v) => !v)} aria-expanded={expanded}>
          {expanded ? 'Show fewer lines' : 'Show all'}
        </Button>
      )}
    </div>
  );
}

interface BlockProps {
  example: FixCodeExample;
  index: number;
  presentation: FixPresentation;
  /** Present on the guided fix page; the group page shows generic examples, which have no copy event. */
  context?: { source: ProblemSource; findingId: string; recommendationId: string };
}

export function FixCodeBlock({ example: raw, index, presentation, context }: BlockProps) {
  // The API may omit optional fields (`before`, `after`, `placeholders`) instead of sending null/empty; never let that crash the page.
  const example: FixCodeExample = { ...raw, before: raw.before ?? null, after: raw.after ?? '', placeholders: raw.placeholders ?? [] };
  const { copyLabel } = presentationView(presentation);
  const [wrap, setWrap] = useState(readWrap);
  const [copied, setCopied] = useState(false);
  const [message, setMessage] = useState('');
  const [manual, setManual] = useState(false);
  const manualRef = useRef<HTMLTextAreaElement>(null);
  const headingId = `fix-code-${example.id}`;

  useEffect(() => {
    if (manual) manualRef.current?.select();
  }, [manual]);

  const onCopy = async () => {
    const result = await copyText(example.after); // exactly the suggested code, as text
    if (result === 'copied') {
      setManual(false);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 2000);
      const n = example.placeholders.length;
      const reminder = presentation === 'ManualReviewRequired' ? ` ${FIX_COPY.reviewAlways}` : '';
      setMessage((n ? copiedWithPlaceholders(n) : FIX_COPY.copied) + reminder);
      // Fire-and-forget: a failed or rate-limited audit call never reaches the user.
      if (context) void recordFixCopy(context.source, context.findingId, context.recommendationId, example.id).catch(() => undefined);
    } else {
      setManual(true);
      setMessage(FIX_COPY.copyFallback);
    }
  };

  return (
    <section className="so-fixcode" aria-labelledby={headingId}>
      <div className="so-fixcode__head">
        <h4 id={headingId} className="so-fixcode__title">{example.label}</h4>
        <span className="so-badge">{LANGUAGE_LABELS[example.language] ?? example.language}</span>
        {example.targetSelector && (
          <>
            <code className="so-a11y-selector">{showBidi(example.targetSelector)}</code>
            <CopyButton text={example.targetSelector} label="Copy selector" done="Selector copied" />
          </>
        )}
      </div>

      <div className="so-fixcode__cols">
        {example.before !== null ? (
          <div>
            <CodeView label={FIX_COPY.before} code={example.before} index={index} wrap={wrap} />
            {example.beforeTruncated && <p className="so-text-muted so-small">{FIX_COPY.truncated}</p>}
          </div>
        ) : null}
        <CodeView
          label={example.before === null ? FIX_COPY.addThis : FIX_COPY.after}
          code={example.after}
          index={index}
          wrap={wrap}
          placeholders={example.placeholders}
          diffAgainst={example.before}
        />
      </div>

      <PlaceholderList placeholders={example.placeholders} />

      <div className="so-fixcode__actions">
        <Button type="button" variant={presentation === 'ReadyToUse' ? 'primary' : 'default'} onClick={onCopy}>
          {copied ? FIX_COPY.copiedButton : copyLabel}
        </Button>
        <label className="so-small">
          <input
            type="checkbox"
            checked={wrap}
            onChange={(e) => { setWrap(e.target.checked); saveWrap(e.target.checked); }}
          />{' '}Wrap lines
        </label>
      </div>

      {manual && (
        <textarea
          ref={manualRef}
          className="so-fixcode__manual"
          readOnly
          rows={Math.min(example.after.split('\n').length, 8)}
          value={example.after}
          aria-label="Suggested code, selected for copying"
        />
      )}
      <span className="visually-hidden" role="status" aria-live="polite">{manual ? '' : message}</span>
      {manual && <p className="so-small" role="alert">{message}</p>}

      {example.notes && <p className="so-text-muted so-small so-fixcode__notes">{example.notes}</p>}
    </section>
  );
}

/** A list of examples; for `ManualReviewRequired` they start collapsed behind a disclosure with a review reminder. */
export function FixExamples({ examples, presentation, context }: {
  examples: FixCodeExample[]; presentation: FixPresentation; context?: BlockProps['context'];
}) {
  const { collapseCode } = presentationView(presentation);
  const [open, setOpen] = useState(!collapseCode);
  if (examples.length === 0) return null;
  return (
    <div className="so-fixcode__list">
      {collapseCode && (
        <Button type="button" onClick={() => setOpen((v) => !v)} aria-expanded={open}>
          {FIX_COPY.showExample}
        </Button>
      )}
      {open && (
        <>
          {collapseCode && <p className="so-small so-fixcode__reminder"><strong>{FIX_COPY.reviewAlways}</strong></p>}
          {examples.map((ex, i) => (
            <FixCodeBlock key={ex.id} example={ex} index={i} presentation={presentation} context={context} />
          ))}
        </>
      )}
      <p className="so-text-muted so-small">{FIX_COPY.reviewAlways}</p>
    </div>
  );
}
