import { useState } from 'react';

interface Props {
  src: string;
  alt: string;
  width: number;
  height: number;
  className?: string;
  priority?: boolean;
}

/**
 * FE-ABOUT-001: approved image with fixed dimensions. Until the business-supplied file is deployed, a failed load
 * keeps the image's slot (tinted by the parent frame) instead of showing a broken-image icon; the alt text stays
 * available to assistive tech.
 */
export function AboutImage({ src, alt, width, height, className = '', priority = false }: Props) {
  const [failed, setFailed] = useState(false);
  if (failed) {
    return (
      <span
        className={`so-about-img so-about-img--pending ${className}`.trim()}
        style={{ aspectRatio: `${width} / ${height}` }}
        {...(alt ? { role: 'img', 'aria-label': alt } : { 'aria-hidden': true })}
      />
    );
  }
  return (
    <img
      className={`so-about-img ${className}`.trim()}
      src={src}
      alt={alt}
      width={width}
      height={height}
      loading={priority ? 'eager' : 'lazy'}
      decoding="async"
      {...(priority ? { fetchpriority: 'high' } : {})}
      onError={() => setFailed(true)}
    />
  );
}
