import { MapPin } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { CONTACT_CONFIG as C } from './contactConfig';
import { OFFICE } from './contactContent';

/**
 * FE-CONTACT-001 §6: approved static map preview with the office marker and label drawn over its centre (no map API
 * key in the frontend). If the image fails, the tinted slot keeps the layout and the marker. Opens Google Maps.
 */
export function OfficeMap() {
  return (
    <a href={C.mapUrl} target="_blank" rel="noopener noreferrer" className="so-contact-map">
      <AboutImage src={OFFICE.map.src} alt="" width={OFFICE.map.width} height={OFFICE.map.height} className="so-contact-map__image" />
      {OFFICE.map.markerInImage ? null : (
        <span className="so-contact-map__marker" aria-hidden="true">
          <span className="so-contact-map__pin"><MapPin size={22} strokeWidth={2.2} /></span>
          <span className="so-contact-map__label">
            <strong>{C.companyName}</strong>
            <span>{C.mapLabel}</span>
          </span>
        </span>
      )}
      <span className="visually-hidden">{OFFICE.mapLinkLabel}: {C.companyName}, {C.addressLines.join(' ')} (opens in new tab)</span>
    </a>
  );
}
