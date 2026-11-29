import type { ConfidenceBand, FixPresentation, FixType } from '../../../types/fixes';
import { FIX_COPY } from '../copy';

export type PresentationTone = 'normal' | 'caution' | 'warning';

/** The server decides `presentation`; this is the only place it is mapped to UI. Nothing here computes confidence. */
export function presentationView(p: FixPresentation): { label: string; tone: PresentationTone; copyLabel: string; collapseCode: boolean } {
  switch (p) {
    case 'ManualReviewRequired':
      return { label: FIX_COPY.presentation.ManualReviewRequired, tone: 'warning', copyLabel: FIX_COPY.copyExample, collapseCode: true };
    case 'ReviewBeforeUse':
      return { label: FIX_COPY.presentation.ReviewBeforeUse, tone: 'caution', copyLabel: FIX_COPY.copyCode, collapseCode: false };
    default:
      return { label: FIX_COPY.presentation.ReadyToUse, tone: 'normal', copyLabel: FIX_COPY.copyCode, collapseCode: false };
  }
}

export const confidenceLabel = (band: ConfidenceBand, score: number): string => `${band} confidence · ${score}/100`;

const FIX_TYPE_LABELS: Record<FixType, string> = {
  CodeChange: 'Code change', ContentChange: 'Content change', ConfigChange: 'Configuration change', GuidanceOnly: 'Guidance only',
};
export const fixTypeLabel = (t: FixType | string): string => FIX_TYPE_LABELS[t as FixType] ?? t;

const BAND_ICON: Record<string, string> = { High: '●', Medium: '◐', Low: '○' };
export const bandIcon = (band: string): string => BAND_ICON[band] ?? '•';

export const reviewLabel = (r: string): string =>
  r === 'Required' ? 'Manual review required' : r === 'Recommended' ? 'Review recommended' : 'No review needed';

export const LANGUAGE_LABELS: Record<string, string> = {
  html: 'HTML', css: 'CSS', json: 'JSON', nginx: 'nginx', apache: 'Apache', 'iis-xml': 'IIS', text: 'Text',
};
