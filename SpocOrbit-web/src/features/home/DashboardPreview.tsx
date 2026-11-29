import { LayoutDashboard, Search, Globe, FileText, Folder, Settings, ChevronRight, ArrowUp } from '../../components/icons';
import { PREVIEW } from './homeContent';

const MENU_ICONS = [LayoutDashboard, Search, Globe, FileText, Folder, Settings];

const RING_R = 42;
const RING_C = 2 * Math.PI * RING_R;

/** Polyline points for the traffic series inside a 200x80 box. */
function linePoints(series: readonly number[]): string {
  const step = 200 / (series.length - 1);
  return series.map((v, i) => `${(i * step).toFixed(1)},${(76 - (v / 100) * 70).toFixed(1)}`).join(' ');
}

/**
 * FE-HOME-001: static product preview in the hero (reference "Website SEO Health" card). Demo figures only;
 * hidden from assistive tech because it is an illustration, not data.
 */
export function DashboardPreview() {
  const offset = RING_C * (1 - PREVIEW.score / 100);
  const points = linePoints(PREVIEW.trafficSeries);
  return (
    <figure className="so-home-preview" aria-label="SpocOrbit dashboard preview">
      <div className="so-home-preview__frame" aria-hidden="true">
        <aside className="so-home-preview__side">
          <img className="so-home-preview__logo" src="/brand/spocorbit-logo.png" alt="" width={86} height={19} />
          <ul className="so-home-preview__menu">
            {PREVIEW.menu.map((m, i) => {
              const Icon = MENU_ICONS[i];
              return (
                <li key={m} className={`so-home-preview__menu-item${i === 0 ? ' is-active' : ''}`}>
                  <Icon size={11} /> {m}
                </li>
              );
            })}
          </ul>
        </aside>

        <div className="so-home-preview__body">
          <p className="so-home-preview__title">{PREVIEW.title}</p>
          <p className="so-home-preview__site">{PREVIEW.site}</p>

          <div className="so-home-preview__top">
            <div className="so-home-preview__card so-home-preview__score">
              <svg viewBox="0 0 100 100" width="96" height="96">
                <circle cx="50" cy="50" r={RING_R} className="so-home-preview__ring-bg" />
                <circle
                  cx="50" cy="50" r={RING_R}
                  className="so-home-preview__ring"
                  strokeDasharray={RING_C.toFixed(2)}
                  strokeDashoffset={offset.toFixed(2)}
                  transform="rotate(-90 50 50)"
                />
              </svg>
              <div className="so-home-preview__score-text">
                <span className="so-home-preview__score-value">{PREVIEW.score}<small>/100</small></span>
                <span className="so-home-preview__score-label">SEO Score</span>
              </div>
            </div>

            <div className="so-home-preview__card so-home-preview__traffic">
              <div className="so-home-preview__traffic-head">
                <span>{PREVIEW.trafficLabel}</span>
                <span className="so-home-preview__up">{PREVIEW.trafficChange} <ArrowUp size={10} /></span>
              </div>
              <svg viewBox="0 0 200 80" preserveAspectRatio="none" className="so-home-preview__chart">
                {[10, 28, 46, 64].map((y) => <line key={y} x1="0" x2="200" y1={y} y2={y} className="so-home-preview__grid" />)}
                <polyline points={points} className="so-home-preview__line" />
              </svg>
            </div>
          </div>

          <div className="so-home-preview__tiles">
            {PREVIEW.tiles.map((t) => (
              <div key={t.label} className={`so-home-preview__tile so-home-preview__tile--${t.tone}`}>
                <span className="so-home-preview__tile-value">{t.value}</span>
                <span className="so-home-preview__tile-label">{t.label}</span>
              </div>
            ))}
          </div>

          <div className="so-home-preview__card so-home-preview__issues">
            <p className="so-home-preview__issues-title">Top Issues</p>
            <ul>
              {PREVIEW.issues.map((i) => (
                <li key={i.label} className="so-home-preview__issue">
                  <span className={`so-home-preview__dot so-home-preview__dot--${i.tone}`} />
                  <span className="so-home-preview__issue-label">{i.label}</span>
                  <ChevronRight size={11} />
                </li>
              ))}
            </ul>
          </div>
        </div>
      </div>
    </figure>
  );
}
