/** FE-MKT-002 §7 (shared with FE-MKT-003): decorative rising bars and arrow in the final CTA banner's bottom-right corner. */
export function CtaGrowthArt() {
  return (
    <svg className="so-mkt-cta__art" viewBox="0 0 130 90" width="130" height="90" aria-hidden="true">
      <rect x="10" y="62" width="16" height="28" rx="2" />
      <rect x="34" y="50" width="16" height="40" rx="2" />
      <rect x="58" y="36" width="16" height="54" rx="2" />
      <rect x="82" y="22" width="16" height="68" rx="2" />
      <polyline points="4,58 40,38 64,46 112,10" className="so-mkt-cta__art-line" />
      <polygon points="122,2 104,6 116,20" className="so-mkt-cta__art-head" />
    </svg>
  );
}
