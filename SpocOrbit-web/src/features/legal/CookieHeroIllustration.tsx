import { LegalHeroArt } from './LegalHeroArt';

/**
 * FE-LEGAL-003 §2: Cookie Policy hero illustration — the shared legal art (plant, laptop with the official logo,
 * "Cookie Policy" checklist sheet) with a large glossy purple cookie, bitten at the top right, in front of the laptop
 * and sheet as in the reference. Purely decorative.
 */
export function CookieHeroIllustration() {
  return (
    <LegalHeroArt sheetTitle={['Cookie Policy']}>
      <defs>
        <linearGradient id="so-ck-rim" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#efe5ff" />
          <stop offset="0.5" stopColor="#c6a7fb" />
          <stop offset="1" stopColor="#9a6cf0" />
        </linearGradient>
        <radialGradient id="so-ck-body" cx="0.38" cy="0.32" r="0.75">
          <stop offset="0" stopColor="#a56bff" />
          <stop offset="0.55" stopColor="#7424f2" />
          <stop offset="1" stopColor="#4d0cc0" />
        </radialGradient>
        {/* The bite: two overlapping circles removed from the top right. */}
        <mask id="so-ck-bite">
          <rect x="430" y="180" width="380" height="360" fill="#fff" />
          <circle cx="738" cy="236" r="46" fill="#000" />
          <circle cx="770" cy="300" r="40" fill="#000" />
        </mask>
      </defs>
      {/* ---------- Cookie ---------- */}
      <g filter="url(#so-legal-glow)" mask="url(#so-ck-bite)">
        <circle cx="620" cy="350" r="150" fill="url(#so-ck-rim)" />
        <circle cx="620" cy="350" r="128" fill="url(#so-ck-body)" />
        <path d="M520 290a128 128 0 0 1 150-66c-60 4-120 34-150 92Z" fill="#ffffff" opacity="0.16" />
        {/* Chips */}
        <circle cx="566" cy="300" r="20" fill="#f6f1ff" />
        <circle cx="548" cy="392" r="16" fill="#f6f1ff" />
        <circle cx="624" cy="356" r="22" fill="#f6f1ff" />
        <circle cx="690" cy="404" r="18" fill="#f6f1ff" />
        <circle cx="612" cy="440" r="14" fill="#f6f1ff" />
        <circle cx="664" cy="296" r="9" fill="#f6f1ff" />
      </g>
    </LegalHeroArt>
  );
}
