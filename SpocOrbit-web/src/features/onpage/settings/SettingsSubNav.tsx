import { Bell, Calendar, Layers, Settings, Target, type IconComponent } from '../../../components/icons';
import { SETTINGS_SECTIONS, type SettingsSectionId } from './lib';

// DG-ON-016-FE: left sub-navigation (becomes a horizontal pill row below 1200px). Buttons, not links: they jump within the page.

const ICON: Record<SettingsSectionId, IconComponent> = {
  'crawl-schedule': Calendar,
  'auto-run-modules': Layers,
  'crawl-scope': Target,
  'advanced-settings': Settings,
  notifications: Bell,
};

export function SettingsSubNav({ active, onSelect }: { active: SettingsSectionId; onSelect: (id: SettingsSectionId) => void }) {
  return (
    <nav className="so-onset__subnav" aria-label="Settings sections">
      <ul>
        {SETTINGS_SECTIONS.map((s) => {
          const Icon = ICON[s.id];
          const current = s.id === active;
          return (
            <li key={s.id}>
              <button type="button" className={`so-onset__subnav-item${current ? ' so-onset__subnav-item--active' : ''}`}
                aria-current={current ? 'true' : undefined} aria-controls={`so-onset-${s.id}`} onClick={() => onSelect(s.id)}>
                <Icon size={18} />{s.label}
              </button>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}
