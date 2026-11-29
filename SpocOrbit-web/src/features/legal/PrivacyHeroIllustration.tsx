import { LegalHeroArt } from './LegalHeroArt';

/**
 * FE-LEGAL-001 §2: Privacy Policy hero illustration — the shared legal art (plant, laptop with the official logo,
 * "Privacy Policy" checklist sheet) with a glossy security shield and padlock in front. Purely decorative.
 */
export function PrivacyHeroIllustration() {
  return (
    <LegalHeroArt sheetTitle={['Privacy Policy']}>
      <defs>
        <linearGradient id="so-pp-rim" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#efe5ff" />
          <stop offset="0.5" stopColor="#c6a7fb" />
          <stop offset="1" stopColor="#9a6cf0" />
        </linearGradient>
        <linearGradient id="so-pp-shield" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#a56bff" />
          <stop offset="0.55" stopColor="#7424f2" />
          <stop offset="1" stopColor="#4d0cc0" />
        </linearGradient>
      </defs>
      {/* ---------- Shield and padlock ---------- */}
      <g transform="rotate(4 610 360)" filter="url(#so-legal-glow)">
        <path d="M610 204c48 26 96 36 142 40v86c0 104-58 158-142 188-84-30-142-84-142-188v-86c46-4 94-14 142-40Z" fill="url(#so-pp-rim)" />
        <path d="M610 232c40 20 80 30 116 34v68c0 86-48 132-116 158-68-26-116-72-116-158v-68c36-4 76-14 116-34Z" fill="url(#so-pp-shield)" />
        <path d="M610 232c40 20 80 30 116 34v30C660 300 560 280 494 300v-34c36-4 76-14 116-34Z" fill="#ffffff" opacity="0.12" />
        <path d="M568 352v-26a42 42 0 0 1 84 0v26" fill="none" stroke="#f6f1ff" strokeWidth="20" strokeLinecap="round" />
        <rect x="546" y="346" width="128" height="92" rx="14" fill="#f6f1ff" />
        <circle cx="610" cy="384" r="12" fill="#4a12b0" />
        <path d="M604 388h12l3 26h-18Z" fill="#4a12b0" />
      </g>
    </LegalHeroArt>
  );
}
