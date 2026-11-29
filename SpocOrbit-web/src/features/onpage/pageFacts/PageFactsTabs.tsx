import { useRef, type KeyboardEvent } from 'react';
import { Activity, FileText, Image, Link2, ListChecks, Network, type IconComponent } from '../../../components/icons';
import type { TabProps } from './Controls';
import { HeadingsTab, ImagesTab, LinksTab, ResponseTab, StructuredDataTab } from './ElementsTab';
import { PagesTab } from './PagesTab';
import { FACTS_TABS, type FactsTab } from './lib';

// DG-ON-003: the six extracted-elements tabs. One is active at a time; its data loads only when it is selected.

const ICONS: Record<FactsTab, IconComponent> = {
  pages: FileText, headings: ListChecks, images: Image, links: Link2, structuredData: Network, response: Activity,
};

interface Props extends TabProps {
  active: FactsTab;
  onSelect: (tab: FactsTab) => void;
}

export function PageFactsTabs({ active, onSelect, ...tab }: Props) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});

  const onKeyDown = (e: KeyboardEvent) => {
    const i = FACTS_TABS.findIndex((t) => t.key === active);
    let next = -1;
    if (e.key === 'ArrowRight') next = (i + 1) % FACTS_TABS.length;
    else if (e.key === 'ArrowLeft') next = (i - 1 + FACTS_TABS.length) % FACTS_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = FACTS_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    onSelect(FACTS_TABS[next].key);
    refs.current[FACTS_TABS[next].key]?.focus();
  };

  return (
    <div className="so-pf-tabs-card">
      <div className="so-pf-tabs" role="tablist" aria-label="Extracted elements" onKeyDown={onKeyDown}>
        {FACTS_TABS.map((t) => {
          const Icon = ICONS[t.key];
          const selected = t.key === active;
          return (
            <button
              key={t.key}
              ref={(el) => { refs.current[t.key] = el; }}
              type="button"
              role="tab"
              id={`pf-tab-${t.key}`}
              aria-selected={selected}
              aria-controls="pf-tabpanel"
              tabIndex={selected ? 0 : -1}
              className="so-pf-tab"
              onClick={() => onSelect(t.key)}
            >
              <Icon size={16} />{t.label}
            </button>
          );
        })}
      </div>
      <div className="so-pf-tabpanel" role="tabpanel" id="pf-tabpanel" aria-labelledby={`pf-tab-${active}`}>
        {active === 'pages' && <PagesTab {...tab} />}
        {active === 'headings' && <HeadingsTab {...tab} />}
        {active === 'images' && <ImagesTab {...tab} />}
        {active === 'links' && <LinksTab {...tab} />}
        {active === 'structuredData' && <StructuredDataTab {...tab} />}
        {active === 'response' && <ResponseTab {...tab} />}
      </div>
    </div>
  );
}
