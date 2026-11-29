import { ChainLink, Check } from '../../components/icons';
import { OFFPAGE_WHY } from './offPageSeoContent';

/**
 * FE-MKT-002 §4: backlink network illustration: a browser window with a central link badge and approved
 * referring-domain cards on both sides. Decorative; the inner markup is hidden from assistive tech.
 */
export function BacklinkNetworkIllustration() {
  const { left, right } = OFFPAGE_WHY.domains;
  const chip = (d: string, side: 'left' | 'right', i: number) => (
    <li key={d} className={`so-mkt-net__chip so-mkt-net__chip--${side}-${i + 1}`}>
      <span className="so-mkt-net__check"><Check size={11} strokeWidth={3} /></span>
      {d}
    </li>
  );
  return (
    <figure className="so-mkt-net" aria-label={`Illustrative backlink network: links from ${[...left, ...right].join(', ')}`}>
      <div className="so-mkt-net__stage" aria-hidden="true">
        <div className="so-mkt-net__window">
          <div className="so-mkt-net__bar">
            <span /><span /><span />
          </div>
          <div className="so-mkt-net__lines">
            <span /><span /><span /><span />
          </div>
          <span className="so-mkt-net__hub"><ChainLink size={46} strokeWidth={2.2} /></span>
        </div>
        <ul className="so-mkt-net__chips">
          {left.map((d, i) => chip(d, 'left', i))}
          {right.map((d, i) => chip(d, 'right', i))}
        </ul>
      </div>
    </figure>
  );
}
