import { brand } from '../brand/brand';

/**
 * SpocOrbit logo (full lockup: mark + wordmark + tagline). `height` is the rendered height in px;
 * the width follows the artwork's aspect ratio (2040x449).
 */
export function Logo({ height = 44 }: { height?: number }) {
  return (
    <img
      className="so-logo"
      src="/brand/spocorbit-logo.png"
      alt={brand.productName}
      height={height}
      width={Math.round(height * (2040 / 449))}
      style={{ height, width: 'auto', maxWidth: '100%' }}
    />
  );
}
