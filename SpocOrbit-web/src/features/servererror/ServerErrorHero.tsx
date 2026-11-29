import { SERVER_ERROR_HERO as H } from './serverErrorContent';

/** FE-500-001 §4: centred 500 illustration, heading and messages. The art is decorative; the h1 carries the meaning. */
export function ServerErrorHero() {
  const art = H.illustration;
  return (
    <section className="so-500-hero" aria-labelledby="so-500-title">
      <div className="so-public-container">
        <img
          className="so-500-hero__art"
          src={art.src}
          width={art.width}
          height={art.height}
          alt=""
          aria-hidden="true"
          decoding="async"
        />
        <h1 id="so-500-title" className="so-500-hero__title">{H.title}</h1>
        <p className="so-500-hero__description">{H.description}</p>
        <p className="so-500-hero__support">
          {H.support[0]}
          <br />
          {H.support[1]}
        </p>
      </div>
    </section>
  );
}
