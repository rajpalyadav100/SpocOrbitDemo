import { useState } from 'react';
import { ChevronLeft, ChevronRight } from '../../components/icons';
import { TESTIMONIALS } from './homeContent';

/**
 * FE-HOME-001 §8: testimonial carousel. The prev/next buttons rotate the cards (wrapping around); CSS shows three
 * on desktop, two on tablet and one on mobile, always starting from the current card. No autoplay.
 */
export function Testimonials() {
  const items = TESTIMONIALS.items;
  const [start, setStart] = useState(0);
  const ordered = [...items.slice(start), ...items.slice(0, start)];
  const move = (delta: number) => setStart((s) => (s + delta + items.length) % items.length);

  return (
    <section className="so-home-section so-home-section--tight" aria-labelledby="so-home-testimonials-title">
      <div className="so-public-container">
        <div className="so-home-testimonials__head">
          <h2 id="so-home-testimonials-title" className="so-home-testimonials__title">{TESTIMONIALS.title}</h2>
          <div className="so-home-testimonials__controls">
            <button type="button" className="so-home-round-btn" aria-label="Previous testimonial" aria-controls="so-home-testimonials-track" onClick={() => move(-1)}>
              <ChevronLeft size={18} />
            </button>
            <button type="button" className="so-home-round-btn" aria-label="Next testimonial" aria-controls="so-home-testimonials-track" onClick={() => move(1)}>
              <ChevronRight size={18} />
            </button>
          </div>
        </div>
        <div className="so-home-testimonials" role="region" aria-roledescription="carousel" aria-label="Customer testimonials">
          <p className="visually-hidden" aria-live="polite">{`Showing testimonial ${start + 1} of ${items.length}: ${ordered[0].name}`}</p>
          <ul id="so-home-testimonials-track" className="so-home-testimonials__track">
            {ordered.map((t) => (
              <li key={t.name} className="so-home-testimonial" aria-roledescription="slide">
                <img className="so-home-testimonial__photo" src={t.photo} alt={t.name} width={64} height={64} loading="lazy" decoding="async" />
                <figure className="so-home-testimonial__body">
                  <blockquote className="so-home-testimonial__quote">“{t.quote}”</blockquote>
                  <figcaption>
                    <span className="so-home-testimonial__name">{t.name}</span>
                    <span className="so-home-testimonial__role">{t.role}</span>
                  </figcaption>
                </figure>
              </li>
            ))}
          </ul>
        </div>
      </div>
    </section>
  );
}
