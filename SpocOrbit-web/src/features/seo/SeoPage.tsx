import { useEffect, useMemo, useState } from 'react';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { fetchWebsites } from '../websites/websitesSlice';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { PaidFeatureNotice } from '../../components/PaidFeatureNotice';
import { PAID_FEATURE, usePlanFeature } from '../billing/usePlanFeature';
import { toErrorMessage } from '../../api/client';
import { getSeoFindings, updateSeoFindingStatus, generateSeoCopySuggestion } from '../../api/seoApi';
import { Link } from 'react-router-dom';
import { problemFixPath } from '../fixes/lib/routes';
import { VERIFY_COPY } from '../verification/copy';
import { isVerificationRequired, workflowStatusLabel } from '../verification/lib';
import type { SeoFindingsResponse, SeoFilters, SeoCategory, SeoSeverity, FindingStatus, SeoCopySuggestion } from '../../types/seo';

const CATEGORIES: SeoCategory[] = ['Content', 'Indexability', 'Links', 'Media', 'Security', 'StructuredData', 'CanonicalRedirects'];
const SEVERITIES: SeoSeverity[] = ['Error', 'Warning', 'Info'];
const STATUSES: FindingStatus[] = ['Open', 'Resolved', 'Ignored'];

// Rule families the AI assistant can generate real, page-grounded content for.
const COPY_RULE_PREFIXES = ['SEO_TITLE', 'SEO_META_DESC', 'SEO_H1_MISSING', 'SEO_STRUCTURED_DATA', 'SEO_IMG_ALT'];
export const isCopyRule = (ruleCode: string) => COPY_RULE_PREFIXES.some((p) => ruleCode.startsWith(p));

// Button label varies by rule so it's clear what will actually be generated.
export const suggestionButtonLabel = (ruleCode: string): string => {
  if (ruleCode.startsWith('SEO_STRUCTURED_DATA')) return '✨ Generate schema.org markup';
  if (ruleCode.startsWith('SEO_H1_MISSING')) return '✨ Suggest a heading';
  if (ruleCode.startsWith('SEO_IMG_ALT')) return '✨ Suggest alt text';
  return '✨ Write me a better title & description';
};

function sevClass(sev: string): string {
  return `so-badge so-sev so-sev--${sev.toLowerCase()}`;
}

export function SeoPage() {
  const dispatch = useAppDispatch();
  const websites = useAppSelector((s) => s.websites.items);

  const [websiteId, setWebsiteId] = useState<string>('');
  const [filters, setFilters] = useState<SeoFilters>({});
  const [data, setData] = useState<SeoFindingsResponse | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [expanded, setExpanded] = useState<string | null>(null);
  const [updatingId, setUpdatingId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [suggestions, setSuggestions] = useState<Record<string, SeoCopySuggestion>>({});
  const [suggestingId, setSuggestingId] = useState<string | null>(null);
  const [suggestError, setSuggestError] = useState<string | null>(null);
  // PLAN-FREE-001: AI copy suggestions call a paid AI provider; findings and rule tips stay available.
  const aiLocked = usePlanFeature(PAID_FEATURE.ai).locked;

  useEffect(() => {
    void dispatch(fetchWebsites());
  }, [dispatch]);

  // Default to the first website once the list loads.
  useEffect(() => {
    if (!websiteId && websites.length > 0) setWebsiteId(websites[0].id);
  }, [websites, websiteId]);

  useEffect(() => {
    if (!websiteId) return;
    setLoading(true);
    setError(null);
    getSeoFindings(websiteId, filters)
      .then(setData)
      .catch((e) => setError(toErrorMessage(e)))
      .finally(() => setLoading(false));
  }, [websiteId, filters]);

  const summary = data?.summary;
  const findings = data?.findings ?? [];

  const setFilter = (key: keyof SeoFilters, value: string) =>
    setFilters((f) => ({ ...f, [key]: value === '' ? undefined : (value as never) }));

  // User acted on the suggested fix: mark the finding Resolved (fixed it) or Ignored (won't-fix).
  // It automatically re-opens if the crawler detects the same issue again later.
  const handleStatusChange = async (findingId: string, status: FindingStatus) => {
    if (!websiteId) return;
    setUpdatingId(findingId);
    setActionError(null);
    try {
      const updated = await updateSeoFindingStatus(websiteId, findingId, status);
      setData((prev) =>
        prev
          ? { ...prev, findings: prev.findings.map((f) => (f.id === findingId ? updated : f)) }
          : prev,
      );
    } catch (e) {
      setActionError(isVerificationRequired(e) ? VERIFY_COPY.required : toErrorMessage(e));
    } finally {
      setUpdatingId(null);
    }
  };

  const websiteOptions = useMemo(
    () => websites.map((w) => ({ id: w.id, label: w.name })),
    [websites],
  );

  // Asks the AI copy assistant for a page-specific title/meta description, grounded in
  // the page's live content rather than the generic rule tip.
  const handleGetSuggestion = async (findingId: string) => {
    if (!websiteId) return;
    setSuggestingId(findingId);
    setSuggestError(null);
    try {
      const suggestion = await generateSeoCopySuggestion(websiteId, findingId);
      setSuggestions((prev) => ({ ...prev, [findingId]: suggestion }));
    } catch (e) {
      setSuggestError(toErrorMessage(e));
    } finally {
      setSuggestingId(null);
    }
  };

  const copyToClipboard = (text: string) => {
    void navigator.clipboard.writeText(text);
  };

  return (
    <>
      <PageHeader eyebrow="Monitoring" title="SEO issues" description="Problems found by the SEO scanner during crawls." />

      <Card>
        <div className="so-seo-filters">
          <label className="so-field-inline">
            <span>Website</span>
            <select value={websiteId} onChange={(e) => setWebsiteId(e.target.value)}>
              {websiteOptions.length === 0 && <option value="">No websites</option>}
              {websiteOptions.map((w) => (
                <option key={w.id} value={w.id}>{w.label}</option>
              ))}
            </select>
          </label>
          <label className="so-field-inline">
            <span>Category</span>
            <select value={filters.category ?? ''} onChange={(e) => setFilter('category', e.target.value)}>
              <option value="">All</option>
              {CATEGORIES.map((c) => <option key={c} value={c}>{workflowStatusLabel(c)}</option>)}
            </select>
          </label>
          <label className="so-field-inline">
            <span>Severity</span>
            <select value={filters.severity ?? ''} onChange={(e) => setFilter('severity', e.target.value)}>
              <option value="">All</option>
              {SEVERITIES.map((c) => <option key={c} value={c}>{workflowStatusLabel(c)}</option>)}
            </select>
          </label>
          <label className="so-field-inline">
            <span>Status</span>
            <select value={filters.status ?? ''} onChange={(e) => setFilter('status', e.target.value)}>
              <option value="">All</option>
              {STATUSES.map((c) => <option key={c} value={c}>{workflowStatusLabel(c)}</option>)}
            </select>
          </label>
        </div>

        {summary && (
          <div className="so-seo-summary">
            <span>{summary.total} issue{summary.total === 1 ? '' : 's'}</span>
            <span className="so-sev so-sev--error">{summary.errors} errors</span>
            <span className="so-sev so-sev--warning">{summary.warnings} warnings</span>
            <span className="so-sev so-sev--info">{summary.infos} info</span>
          </div>
        )}
      </Card>

      <Card>
        <h3 className="so-card__title">Findings</h3>
        {loading && <p className="so-text-muted mb-0">Loading findings…</p>}
        {error && <Alert variant="error">{error}</Alert>}
        {!loading && !error && findings.length === 0 && (
          <div className="so-empty">
            <div className="so-empty__title">No issues found</div>
            <div className="so-text-muted">Run a crawl on a verified website to populate SEO findings.</div>
          </div>
        )}

        {actionError && <Alert variant="error">{actionError}</Alert>}
        {suggestError && <Alert variant="error">{suggestError}</Alert>}
        {aiLocked && <PaidFeatureNotice title="AI copy suggestions">Page-specific title, meta description and alt-text suggestions use a paid AI provider. The rule-based fix tips below stay available.</PaidFeatureNotice>}

        {findings.length > 0 && (
          <ul className="so-finding-list">
            {findings.map((f) => (
              <li key={f.id} className="so-finding">
                <button type="button" className="so-finding__head" onClick={() => setExpanded(expanded === f.id ? null : f.id)}>
                  <span className={sevClass(f.severity)}>{f.severity}</span>
                  <span className="so-finding__rule" title={f.ruleCode}>{f.ruleCode}</span>
                  <span className="so-finding__cat so-text-muted" title={f.category}>{f.category}</span>
                  <span className="so-finding__url so-text-muted" title={f.url}>{f.url}</span>
                  {f.status !== 'Open' && (
                    <span className={`so-badge so-status so-status--${f.status.toLowerCase()}`}>{f.status}</span>
                  )}
                </button>
                {expanded === f.id && (
                  <div className="so-finding__detail">
                    {f.evidence && (
                      <div className="so-finding__evidence">
                        <div className="so-text-muted so-small">What we found</div>
                        <code>{f.evidence}</code>
                      </div>
                    )}
                    <div className="so-finding__suggestion">
                      <div className="so-text-muted so-small">Suggested fix</div>
                      <p className="so-finding__desc">{f.description}</p>
                    </div>

                    {isCopyRule(f.ruleCode) && !aiLocked && (
                      <div className="so-finding__ai">
                        {!suggestions[f.id] ? (
                          <Button
                            variant="default"
                            disabled={suggestingId === f.id}
                            onClick={() => handleGetSuggestion(f.id)}
                          >
                            {suggestingId === f.id ? 'Reading the page…' : suggestionButtonLabel(f.ruleCode)}
                          </Button>
                        ) : (
                          <div className="so-ai-suggestion">
                            <div className="so-text-muted so-small">AI suggestion, based on this page's actual content</div>
                            {suggestions[f.id].suggestedTitle && (
                              <div className="so-ai-suggestion__row">
                                <div>
                                  <span className="so-ai-suggestion__label">Title</span>
                                  <p className="so-ai-suggestion__text">{suggestions[f.id].suggestedTitle}</p>
                                </div>
                                <Button variant="default" onClick={() => copyToClipboard(suggestions[f.id].suggestedTitle!)}>Copy</Button>
                              </div>
                            )}
                            {suggestions[f.id].suggestedMetaDescription && (
                              <div className="so-ai-suggestion__row">
                                <div>
                                  <span className="so-ai-suggestion__label">Meta description</span>
                                  <p className="so-ai-suggestion__text">{suggestions[f.id].suggestedMetaDescription}</p>
                                </div>
                                <Button variant="default" onClick={() => copyToClipboard(suggestions[f.id].suggestedMetaDescription!)}>Copy</Button>
                              </div>
                            )}
                            {suggestions[f.id].suggestedH1 && (
                              <div className="so-ai-suggestion__row">
                                <div>
                                  <span className="so-ai-suggestion__label">H1 heading</span>
                                  <p className="so-ai-suggestion__text">{suggestions[f.id].suggestedH1}</p>
                                </div>
                                <Button variant="default" onClick={() => copyToClipboard(suggestions[f.id].suggestedH1!)}>Copy</Button>
                              </div>
                            )}
                            {suggestions[f.id].suggestedJsonLd && (
                              <div className="so-ai-suggestion__row">
                                <div className="so-ai-suggestion__jsonld-wrap">
                                  <span className="so-ai-suggestion__label">JSON-LD (paste inside a &lt;script type="application/ld+json"&gt; tag)</span>
                                  <pre className="so-ai-suggestion__jsonld">{suggestions[f.id].suggestedJsonLd}</pre>
                                </div>
                                <Button variant="default" onClick={() => copyToClipboard(suggestions[f.id].suggestedJsonLd!)}>Copy</Button>
                              </div>
                            )}
                            {suggestions[f.id].suggestedAltTexts && suggestions[f.id].suggestedAltTexts!.length > 0 && (
                              <div>
                                <span className="so-ai-suggestion__label">Alt text (best-effort — the AI can't see the image, only its filename and page context)</span>
                                {suggestions[f.id].suggestedAltTexts!.map((a) => (
                                  <div key={a.imageUrl} className="so-ai-suggestion__row">
                                    <div>
                                      <p className="so-ai-suggestion__img-url so-text-muted so-small">{a.imageUrl}</p>
                                      <p className="so-ai-suggestion__text">{a.suggestedAlt}</p>
                                    </div>
                                    <Button variant="default" onClick={() => copyToClipboard(a.suggestedAlt)}>Copy</Button>
                                  </div>
                                ))}
                              </div>
                            )}
                            <p className="so-text-muted so-small so-ai-suggestion__rationale">{suggestions[f.id].rationale}</p>
                            <Button
                              variant="default"
                              disabled={suggestingId === f.id}
                              onClick={() => handleGetSuggestion(f.id)}
                            >
                              {suggestingId === f.id ? 'Reading the page…' : 'Regenerate'}
                            </Button>
                          </div>
                        )}
                      </div>
                    )}
                    <div className="so-finding__actions">
                      <a className="so-finding__link" href={f.url} target="_blank" rel="noreferrer">Open affected URL ↗</a>
                      <div className="so-finding__buttons">
                        <Button
                          variant="default"
                          disabled={updatingId === f.id || f.status === 'Ignored'}
                          onClick={() => handleStatusChange(f.id, 'Ignored')}
                        >
                          Ignore
                        </Button>
                        {f.status !== 'Resolved' && (
                          <Link to={problemFixPath('Seo', f.id)} className="btn so-btn so-btn-primary">{VERIFY_COPY.button}</Link>
                        )}
                      </div>
                    </div>
                    <p className="so-text-muted so-small so-finding__note">
                      We re-check this on every crawl — if the issue is still there, it reopens automatically.
                    </p>
                  </div>
                )}
              </li>
            ))}
          </ul>
        )}
      </Card>
    </>
  );
}
