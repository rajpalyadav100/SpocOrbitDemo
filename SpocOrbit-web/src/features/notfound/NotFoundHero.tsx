import { NOT_FOUND_HERO as H } from './notFoundContent';

/** FE-404-001 §4: centred 404 illustration, heading and message. The art is decorative; the h1 carries the meaning. */
export function NotFoundHero() {
  const art = H.illustration;
  return (
    <section className="so-404-hero" aria-labelledby="so-404-title">
      <div className="so-public-container">
        <img
          className="so-404-hero__art"
          src={art.src}
          width={art.width}
          height={art.height}
          alt=""
          aria-hidden="true"
          decoding="async"
        />
        <h1 id="so-404-title" className="so-404-hero__title">{H.title}</h1>
        <p className="so-404-hero__description">{H.description}</p>
      </div>
    </section>
  );
}
