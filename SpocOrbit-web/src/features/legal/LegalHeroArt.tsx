import type { ReactNode } from 'react';

/**
 * FE-LEGAL-001 / FE-LEGAL-002 §2: shared hero illustration for the legal pages, traced from the approved references:
 * plant in a white pot, 3/4-view laptop showing the official SpocOrbit logo, and a stacked checklist sheet titled with
 * the document name. The page's accent (Privacy: shield and padlock; Terms: gavel) is passed as children and drawn on
 * top. One inline SVG (no raster artwork) so the composition scales as a single piece. Purely decorative.
 *
 * Shared defs available to the accent: filter `so-legal-glow`.
 */
export function LegalHeroArt({ sheetTitle, children }: { sheetTitle: readonly string[]; children: ReactNode }) {
  const twoLine = sheetTitle.length > 1;
  return (
    <svg className="so-policy-art" viewBox="0 0 1080 520" aria-hidden="true" focusable="false">
      <defs>
        <filter id="so-legal-shadow" x="-20%" y="-20%" width="140%" height="150%">
          <feDropShadow dx="0" dy="14" stdDeviation="14" floodColor="#3a0d8c" floodOpacity="0.18" />
        </filter>
        <filter id="so-legal-glow" x="-30%" y="-30%" width="160%" height="160%">
          <feDropShadow dx="0" dy="18" stdDeviation="20" floodColor="#5b0fd6" floodOpacity="0.35" />
        </filter>
        <radialGradient id="so-legal-floor" cx="0.5" cy="0.5" r="0.5">
          <stop offset="0" stopColor="#8a2ff8" stopOpacity="0.28" />
          <stop offset="1" stopColor="#8a2ff8" stopOpacity="0" />
        </radialGradient>
        <linearGradient id="so-legal-bezel" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#3b2780" />
          <stop offset="1" stopColor="#1c1140" />
        </linearGradient>
        <linearGradient id="so-legal-display" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#ffffff" />
          <stop offset="0.7" stopColor="#f5f0ff" />
          <stop offset="1" stopColor="#e7dcfd" />
        </linearGradient>
        <linearGradient id="so-legal-deck" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#f6f2ff" />
          <stop offset="1" stopColor="#ddd0fb" />
        </linearGradient>
        <linearGradient id="so-legal-leaf" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#7cc27d" />
          <stop offset="1" stopColor="#3f8a4f" />
        </linearGradient>
        <linearGradient id="so-legal-pot" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0" stopColor="#ffffff" />
          <stop offset="1" stopColor="#e4d9fb" />
        </linearGradient>
      </defs>

      {/* Floor glow */}
      <ellipse cx="560" cy="470" rx="520" ry="48" fill="url(#so-legal-floor)" />

      {/* ---------- Checklist sheets (behind the accent) ---------- */}
      <g filter="url(#so-legal-shadow)">
        <path d="M742 82 1072 70 1078 486 748 470Z" fill="#e9e0fd" stroke="#e9e0fd" strokeWidth="20" strokeLinejoin="round" />
        <path d="M728 70 1058 56 1064 474 734 460Z" fill="#ffffff" stroke="#ffffff" strokeWidth="22" strokeLinejoin="round" />
      </g>
      <g transform="rotate(-2.4 900 260)">
        {twoLine ? (
          // FE-LEGAL-002: "Terms & / Conditions" is centred on two lines, without the rules below.
          <text x="908" y="128" textAnchor="middle" fontFamily="var(--so-font-display), Poppins, sans-serif" fontSize="40" fontWeight="700" fill="#1d0f45">
            {sheetTitle.map((line, i) => (
              <tspan key={line} x="908" dy={i === 0 ? 0 : 46}>{line}</tspan>
            ))}
          </text>
        ) : (
          <>
            <text x="786" y="146" fontFamily="var(--so-font-display), Poppins, sans-serif" fontSize="38" fontWeight="700" fill="#1d0f45">
              {sheetTitle[0]}
            </text>
            <path d="M790 186h250M790 212h205" stroke="#b892f6" strokeWidth="8" strokeLinecap="round" />
          </>
        )}
        {[262, 330, 398].map((y) => (
          <g key={y}>
            <circle cx="808" cy={y} r="24" fill="#6a1ff0" />
            <circle cx="808" cy={y} r="24" fill="none" stroke="#d9c6ff" strokeWidth="4" />
            <path d={`M797 ${y}l8 8 14-16`} fill="none" stroke="#fff" strokeWidth="6" strokeLinecap="round" strokeLinejoin="round" />
            <path d={`M852 ${y - 10}h196M852 ${y + 14}h150`} stroke="#c9adfa" strokeWidth="8" strokeLinecap="round" />
          </g>
        ))}
      </g>

      {/* ---------- Laptop (3/4 view) ---------- */}
      <g filter="url(#so-legal-shadow)">
        {/* Deck: front edge, top surface, keyboard, touchpad */}
        <path d="M28 442 538 470 540 484 30 456Z" fill="#c9b5f6" />
        <path d="M222 388 694 394 538 470 28 442Z" fill="url(#so-legal-deck)" />
        <path d="M232 396 640 401 556 432 150 424Z" fill="#2d1f5e" />
        <path d="M244 400 628 405M226 408 612 413M206 416 596 421" stroke="#4a3a86" strokeWidth="2" />
        <path d="M222 436 352 439 340 456 205 452Z" fill="#ebe3fd" />
        {/* Screen */}
        <path d="M258 60 684 38 670 390 222 390Z" fill="url(#so-legal-bezel)" />
        <path d="M274 78 666 58 654 372 240 372Z" fill="url(#so-legal-display)" />
        <circle cx="471" cy="52" r="3" fill="#5a4a99" />
      </g>
      <image
        href="/brand/spocorbit-logo.png"
        x="300"
        y="168"
        width="296"
        height="65"
        preserveAspectRatio="xMidYMid meet"
        transform="rotate(-3 448 200)"
      />

      {/* ---------- Plant ---------- */}
      <g>
        <path d="M128 318C126 270 124 230 128 150" stroke="#3f7d4e" strokeWidth="4" fill="none" />
        <path d="M128 318C118 290 96 260 60 220" stroke="#3f7d4e" strokeWidth="4" fill="none" />
        <path d="M130 318C140 292 160 268 196 246" stroke="#3f7d4e" strokeWidth="4" fill="none" />
        <path d="M128 150C96 128 92 70 112 30c34 26 46 82 16 120Z" fill="url(#so-legal-leaf)" />
        <path d="M60 220C30 222 8 200 4 178c36-6 66 8 56 42Z" fill="url(#so-legal-leaf)" />
        <path d="M126 262C88 250 74 210 80 182c34 12 54 46 46 80Z" fill="url(#so-legal-leaf)" />
        <path d="M196 246C210 222 230 210 236 204c4 26-12 52-40 42Z" fill="url(#so-legal-leaf)" />
        <path d="M134 230C150 200 178 186 200 184c-6 30-32 50-66 46Z" fill="url(#so-legal-leaf)" />
        <path d="M74 318h112c0 50-14 86-56 88-42-2-56-38-56-88Z" fill="url(#so-legal-pot)" />
        <ellipse cx="130" cy="318" rx="56" ry="10" fill="#f3eefe" />
      </g>

      {children}
    </svg>
  );
}
