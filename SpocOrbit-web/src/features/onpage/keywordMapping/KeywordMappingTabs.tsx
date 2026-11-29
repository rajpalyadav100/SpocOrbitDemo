import { useRef, type KeyboardEvent } from 'react';
import type { KmSummary, KmTabKey } from '../../../types/keywordMapping';
import type { TabProps } from '../pageFacts/Controls';
import { CandidatesTab } from './CandidatesTab';
import { HistoryTab } from './HistoryTab';
import { MappingsTab } from './MappingsTab';
import { KeywordMappingOverview } from './OverviewTab';
import { KM_TABS } from './lib';

// FE-ON-010: the four screens of the page as an ARIA tablist (arrow, Home and End keys). Switching tabs only changes the `tab` query value; website and audit are kept.
// Only the active tab is mounted, so an inactive tab costs no request.

interface Props extends TabProps {
  active: KmTabKey;
  onSelect: (tab: KmTabKey) => void;
  summary: KmSummary;
  websiteUrl: string;
  canWrite: boolean;
  /** Bumped after a mapping change so the tables reload from the backend. */
  tableVersion: number;
  onChanged: () => void;
}

export function KeywordMappingTabs({ active, onSelect, summary, websiteUrl, canWrite, tableVersion, onChanged, websiteId, auditId, params, update }: Props) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const onKeyDown = (e: KeyboardEvent) => {
    const i = KM_TABS.findIndex((t) => t.key === active);
    let next = -1;
    if (e.key === 'ArrowRight') next = (i + 1) % KM_TABS.length;
    else if (e.key === 'ArrowLeft') next = (i - 1 + KM_TABS.length) % KM_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = KM_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    onSelect(KM_TABS[next].key);
    refs.current[KM_TABS[next].key]?.focus();
  };

  const tab: TabProps = { websiteId, auditId, params, update };
  return (
    <div className="so-pf-tabs-card">
      <div className="so-pf-tabs" role="tablist" aria-label="Keyword mapping" onKeyDown={onKeyDown}>
        {KM_TABS.map((t) => (
          <button key={t.key} ref={(el) => { refs.current[t.key] = el; }} type="button" role="tab" id={`km-tab-${t.key}`} aria-selected={t.key === active}
            aria-controls="km-tabpanel" tabIndex={t.key === active ? 0 : -1} className="so-pf-tab" onClick={() => onSelect(t.key)}>
            {t.label}
          </button>
        ))}
      </div>
      <div className="so-pf-tabpanel" role="tabpanel" id="km-tabpanel" aria-labelledby={`km-tab-${active}`}>
        {active === 'overview' && <KeywordMappingOverview summary={summary} websiteId={websiteId} auditId={auditId} />}
        {active === 'mapping' && <MappingsTab {...tab} websiteUrl={websiteUrl} canWrite={canWrite} tableVersion={tableVersion} onChanged={onChanged} />}
        {active === 'cannibalization' && <CandidatesTab {...tab} canWrite={canWrite} tableVersion={tableVersion} />}
        {active === 'history' && <HistoryTab {...tab} tableVersion={tableVersion} />}
      </div>
    </div>
  );
}
