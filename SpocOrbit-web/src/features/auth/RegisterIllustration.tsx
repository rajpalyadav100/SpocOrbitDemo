/**
 * FE-REG-001 §8: robot with headphones giving a thumbs-up, SpocOrbit laptop, rocket, growth arrow and bars, clouds —
 * taken from the approved reference (26_SpocOrbit SaaS Signup Journey.png) at its native size (504x364), edges
 * feathered into the hero background. Swap for the 2× source file when design supplies it (same file name).
 * Decorative: the heading and cards beside it carry the meaning, so the alt text is empty.
 */
export function RegisterIllustration() {
  return (
    <img
      className="so-register-art"
      src="/marketing/register/register-hero.webp"
      alt=""
      width={504}
      height={364}
      decoding="async"
    />
  );
}
