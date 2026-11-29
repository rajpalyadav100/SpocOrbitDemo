import { PARTNERS } from '../marketing/partners';
import { ABOUT_TRUSTED } from './aboutContent';
import { AboutImage } from './AboutImage';

/** FE-ABOUT-001 §7: heading, description and the five approved partner logos (original colours and proportions). */
export function AboutTrusted() {
  return (
    <section className="so-home-section so-about-trusted" aria-labelledby="so-about-trusted-title">
      <div className="so-public-container">
        <h2 id="so-about-trusted-title" className="so-home-heading so-about-trusted__title">{ABOUT_TRUSTED.title}</h2>
        <p className="so-home-subheading so-about-trusted__description">{ABOUT_TRUSTED.description}</p>
        <ul className="so-about-trusted__logos">
          {PARTNERS.map((p) => (
            <li key={p.name}>
              <AboutImage src={p.logo} alt={p.name} width={p.width} height={p.height} />
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
