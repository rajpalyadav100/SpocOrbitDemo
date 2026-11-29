import { LegalHeroArt } from './LegalHeroArt';

const COIN_YS = [452, 432, 412, 392] as const;

/**
 * FE-LEGAL-004 §3: Refund Policy hero illustration — the shared legal art (plant, laptop with the official logo,
 * "Refund Policy" checklist sheet) with a large glossy purple refund badge (white rupee inside two circular arrows) in
 * front of the laptop and sheet, and a stack of gold coins at its lower right, as in the reference. Purely decorative.
 */
export function RefundHeroIllustration() {
  return (
    <LegalHeroArt sheetTitle={['Refund Policy']}>
      <defs>
        <linearGradient id="so-rf-rim" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#efe5ff" />
          <stop offset="0.5" stopColor="#c6a7fb" />
          <stop offset="1" stopColor="#9a6cf0" />
        </linearGradient>
        <radialGradient id="so-rf-body" cx="0.38" cy="0.32" r="0.75">
          <stop offset="0" stopColor="#a56bff" />
          <stop offset="0.55" stopColor="#7424f2" />
          <stop offset="1" stopColor="#4d0cc0" />
        </radialGradient>
        <linearGradient id="so-rf-coin" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#ffd75e" />
          <stop offset="1" stopColor="#e89a12" />
        </linearGradient>
      </defs>
      {/* ---------- Refund badge ---------- */}
      <g filter="url(#so-legal-glow)">
        <circle cx="620" cy="340" r="140" fill="url(#so-rf-rim)" />
        <circle cx="620" cy="340" r="118" fill="url(#so-rf-body)" />
        <path d="M528 284a118 118 0 0 1 140-60c-58 6-110 30-140 84Z" fill="#ffffff" opacity="0.16" />
      </g>
      {/* Two circular arrows around the rupee */}
      <g fill="none" stroke="#f6f1ff" strokeWidth="14" strokeLinecap="round" strokeLinejoin="round">
        <path d="M540 316a84 84 0 0 1 146-36" />
        <path d="M672 252l16 30-34 4" />
        <path d="M700 364a84 84 0 0 1-146 36" />
        <path d="M568 428l-16-30 34-4" />
      </g>
      {/* Rupee sign */}
      <g fill="none" stroke="#ffffff" strokeWidth="13" strokeLinecap="round" strokeLinejoin="round">
        <path d="M590 300h62M590 326h62" />
        <path d="M604 300h8a26 26 0 0 1 0 52h-20l48 46" />
      </g>
      {/* ---------- Gold coin stack ---------- */}
      <g filter="url(#so-legal-shadow)">
        {COIN_YS.map((y) => (
          <g key={y}>
            <rect x="712" y={y} width="104" height="22" rx="4" fill="#d98a0c" />
            <ellipse cx="764" cy={y} rx="52" ry="12" fill="url(#so-rf-coin)" />
            <ellipse cx="764" cy={y} rx="36" ry="7" fill="none" stroke="#f6c247" strokeWidth="3" />
          </g>
        ))}
      </g>
    </LegalHeroArt>
  );
}
