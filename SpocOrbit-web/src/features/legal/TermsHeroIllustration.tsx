import { LegalHeroArt } from './LegalHeroArt';

/**
 * FE-LEGAL-002 §2: Terms & Conditions hero illustration — the shared legal art (plant, laptop with the official logo,
 * "Terms & Conditions" checklist sheet) with a purple gavel resting on its sound block in front of the laptop, the
 * handle reaching over the sheet as in the reference. Purely decorative.
 */
export function TermsHeroIllustration() {
  return (
    <LegalHeroArt sheetTitle={['Terms &', 'Conditions']}>
      <defs>
        <linearGradient id="so-tc-head" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0" stopColor="#a56bff" />
          <stop offset="0.55" stopColor="#7424f2" />
          <stop offset="1" stopColor="#4d0cc0" />
        </linearGradient>
        <linearGradient id="so-tc-handle" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#8b45ff" />
          <stop offset="1" stopColor="#4d0cc0" />
        </linearGradient>
      </defs>
      {/* ---------- Gavel ---------- */}
      <g filter="url(#so-legal-glow)">
        {/* Sound block */}
        <ellipse cx="565" cy="470" rx="100" ry="22" fill="#3a0b94" />
        <path d="M465 450v20a100 22 0 0 0 200 0v-20Z" fill="#5310c4" />
        <ellipse cx="565" cy="450" rx="100" ry="22" fill="url(#so-tc-head)" />
        {/* Head and handle, tilted so the handle runs down and to the right */}
        <g transform="rotate(30 600 330)">
          <rect x="640" y="318" width="250" height="24" rx="12" fill="url(#so-tc-handle)" />
          <circle cx="890" cy="330" r="17" fill="#4a0fb8" />
          <rect x="636" y="312" width="22" height="36" rx="6" fill="#3b0a9e" />
          <rect x="555" y="230" width="90" height="200" rx="16" fill="url(#so-tc-head)" />
          <rect x="551" y="248" width="98" height="20" rx="6" fill="#3b0a9e" />
          <rect x="551" y="392" width="98" height="20" rx="6" fill="#3b0a9e" />
          <rect x="567" y="240" width="14" height="180" rx="7" fill="#ffffff" opacity="0.22" />
        </g>
      </g>
    </LegalHeroArt>
  );
}
