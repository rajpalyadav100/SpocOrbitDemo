import { Check } from '../../components/icons';
import { WHY } from './onPageSeoContent';
import { ScoreRing } from './ScoreRing';

const BAR_W = 14;
const BAR_GAP = 8;
const BASE_Y = 86;

/**
 * FE-MKT-001 §4: SEO audit illustration (browser window, audit checklist, score ring, growth chart).
 * Decorative: the inner markup is hidden from assistive tech.
 */
export function WhyIllustration() {
  return (
    <figure className="so-mkt-why-art" aria-label="Illustrative SEO audit checklist with a score of 92 out of 100">
      <div className="so-mkt-why-art__window" aria-hidden="true">
        <div className="so-mkt-why-art__bar">
          <span /><span /><span />
        </div>
        <div className="so-mkt-why-art__body">
          <ul className="so-mkt-why-art__checklist">
            {WHY.checklist.map((item) => (
              <li key={item}>
                <span className="so-mkt-why-art__check"><Check size={11} strokeWidth={3} /></span>
                {item}
              </li>
            ))}
          </ul>
          <div className="so-mkt-why-art__panel">
            <ScoreRing score={WHY.score} size={104} label={WHY.scoreLabel} />
            <svg className="so-mkt-why-art__chart" viewBox="0 0 160 90" width="160" height="90">
              {WHY.growthBars.map((v, i) => {
                const h = (v / 100) * 80;
                return (
                  <rect
                    key={i}
                    x={22 + i * (BAR_W + BAR_GAP)}
                    y={BASE_Y - h}
                    width={BAR_W}
                    height={h}
                    rx="2"
                    className="so-mkt-why-art__chart-bar"
                  />
                );
              })}
              <polyline points="6,76 34,58 56,64 84,44 110,48 146,16" className="so-mkt-why-art__chart-line" />
              <polygon points="152,10 138,13 148,24" className="so-mkt-why-art__chart-head" />
            </svg>
          </div>
        </div>
      </div>
    </figure>
  );
}
