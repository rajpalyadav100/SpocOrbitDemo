import { Star } from '../../components/icons';
import { TRUSTED } from './homeContent';

/** FE-HOME-001 §3: approved partner logos (image assets, original proportions) and the customer rating badge. */
export function TrustedBy() {
  return (
    <section className="so-home-trusted" aria-labelledby="so-home-trusted-title">
      <div className="so-public-container">
        <h2 id="so-home-trusted-title" className="so-home-trusted__title">{TRUSTED.title}</h2>
        <div className="so-home-trusted__row">
          <ul className="so-home-trusted__logos">
            {TRUSTED.partners.map((p) => (
              <li key={p.name}>
                <img src={p.logo} alt={p.name} width={p.width} height={p.height} loading="lazy" decoding="async" />
              </li>
            ))}
          </ul>
          <div className="so-home-rating">
            <img className="so-home-rating__laurel" src={TRUSTED.rating.laurel} alt="" width={140} height={56} loading="lazy" />
            <div className="so-home-rating__body">
              <span className="so-home-rating__value">{TRUSTED.rating.value}</span>
              <span className="so-home-rating__stars" role="img" aria-label={`Rated ${TRUSTED.rating.value}`}>
                {[0, 1, 2, 3, 4].map((i) => <Star key={i} size={14} />)}
              </span>
              <span className="so-home-rating__label">{TRUSTED.rating.label}</span>
            </div>
          </div>
        </div>
      </div>
    </section>
  );
}
