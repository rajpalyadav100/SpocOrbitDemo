import { useState } from 'react';
import { Link } from 'react-router-dom';
import { toErrorMessage } from '../../api/client';
import { generateSeoCopySuggestion } from '../../api/seoApi';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { PaidFeatureNotice } from '../../components/PaidFeatureNotice';
import { showToast } from '../../components/Toast';
import type { SeoCopySuggestion } from '../../types/seo';
import { PAID_FEATURE, useFeatureUsage, usePlanFeature } from '../billing/usePlanFeature';
import { copyText } from '../fixes/lib/code';
import { httpStatusOf } from '../verification/lib';
import { isCopyRule, suggestionButtonLabel } from './SeoPage';

/** AI credits charged per suggestion; mirrors `SeoService.CopySuggestionCredits`. The backend refuses below this (402). */
export const SEO_SUGGESTION_CREDITS = 10;

interface Props {
  websiteId: string;
  findingId: string;
  ruleCode: string;
}

function Row({ label, text, pre }: { label: string; text: string; pre?: boolean }) {
  const copy = async () => showToast((await copyText(text)) === 'copied' ? 'Copied' : 'Copy is not available in this browser');
  return (
    <div className="so-ai-suggestion__row">
      <div className="so-ai-suggestion__jsonld-wrap">
        <span className="so-ai-suggestion__label">{label}</span>
        {pre ? <pre className="so-ai-suggestion__jsonld">{text}</pre> : <p className="so-ai-suggestion__text">{text}</p>}
      </div>
      <Button type="button" onClick={() => void copy()}>Copy</Button>
    </div>
  );
}

/**
 * FE-ON-016: the page-grounded AI fix inside the finding drawer. Offered for every SEO rule on paid plans: the copy rules
 * also get ready-to-use title/description/H1/JSON-LD/alt text; every rule gets how-to-fix steps and, for markup fixes, a
 * code snippet. Each suggestion uses AI credits, so the action is removed once the plan's credits for the period run out.
 */
export function SeoAiSuggestion({ websiteId, findingId, ruleCode }: Props) {
  const [suggestion, setSuggestion] = useState<SeoCopySuggestion | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [refused, setRefused] = useState(false);
  // PLAN-FREE-001: the assistant calls a paid AI provider.
  const aiLocked = usePlanFeature(PAID_FEATURE.ai).locked;
  const { usage, refresh } = useFeatureUsage(PAID_FEATURE.ai);

  if (aiLocked) return <PaidFeatureNotice compact title="AI fix suggestions" />;

  const remaining = usage?.enabled ? usage.remaining : null;
  const outOfCredits = refused || (remaining !== null && remaining < SEO_SUGGESTION_CREDITS);

  async function generate() {
    setBusy(true);
    setError(null);
    try {
      setSuggestion(await generateSeoCopySuggestion(websiteId, findingId));
      refresh();
    } catch (e) {
      // 402: the credit limit was reached (the plan itself is checked above), so remove the action instead of a dead button.
      if (httpStatusOf(e) === 402) { setRefused(true); refresh(); } else setError(toErrorMessage(e));
    } finally {
      setBusy(false);
    }
  }

  const label = isCopyRule(ruleCode) ? suggestionButtonLabel(ruleCode) : '✨ Show me how to fix this';

  return (
    <div className="so-ai-suggestion">
      {error && <Alert variant="error">{error}</Alert>}
      {suggestion && (
        <>
          <div className="so-text-muted so-small mb-2">AI suggestion, based on this page's actual content</div>
          {suggestion.howToFix && suggestion.howToFix.length > 0 && (
            <div className="mb-2">
              <span className="so-ai-suggestion__label">How to fix</span>
              <ol className="ps-3 mb-0 mt-1">{suggestion.howToFix.map((s, i) => <li key={i}>{s}</li>)}</ol>
            </div>
          )}
          {suggestion.codeSnippet && <Row label="Code to add" text={suggestion.codeSnippet} pre />}
          {suggestion.suggestedTitle && <Row label="Title" text={suggestion.suggestedTitle} />}
          {suggestion.suggestedMetaDescription && <Row label="Meta description" text={suggestion.suggestedMetaDescription} />}
          {suggestion.suggestedH1 && <Row label="H1 heading" text={suggestion.suggestedH1} />}
          {suggestion.suggestedJsonLd && <Row label={'JSON-LD (paste inside a <script type="application/ld+json"> tag)'} text={suggestion.suggestedJsonLd} pre />}
          {suggestion.suggestedAltTexts?.map((a) => <Row key={a.imageUrl} label={`Alt text for ${a.imageUrl}`} text={a.suggestedAlt} />)}
          {suggestion.rationale && <p className="so-text-muted so-small">{suggestion.rationale}</p>}
        </>
      )}
      {outOfCredits ? (
        <p className="so-text-muted so-small mb-0" role="note">
          You have used your plan's AI credits for this period, so new AI suggestions are paused. <Link to="/billing">See usage or upgrade</Link>
        </p>
      ) : (
        <div className="d-flex align-items-center flex-wrap gap-2">
          <Button type="button" onClick={() => void generate()} disabled={busy}>
            {busy ? 'Reading the page…' : suggestion ? 'Regenerate' : label}
          </Button>
          <span className="so-text-muted so-small">
            Uses {SEO_SUGGESTION_CREDITS} AI credits{remaining !== null ? ` · ${remaining} left` : ''}
          </span>
        </div>
      )}
    </div>
  );
}
