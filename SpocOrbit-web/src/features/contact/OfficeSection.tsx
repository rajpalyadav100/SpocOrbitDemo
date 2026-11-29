import { Buildings, MapPin, Send } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { CONTACT_CONFIG as C } from './contactConfig';
import { OFFICE } from './contactContent';

/**
 * FE-CONTACT-001 §5: office photograph | Our Office (company, configured address, map actions).
 * View on Map opens the address on Google Maps; Get Directions and Visit Office open directions to it.
 */
export function OfficeSection() {
  const actions = [
    { label: OFFICE.viewOnMap, href: C.mapUrl, icon: MapPin },
    { label: OFFICE.directions, href: C.directionsUrl, icon: Send },
    { label: OFFICE.visit, href: C.directionsUrl, icon: Buildings },
  ];
  return (
    <section className="so-home-section so-contact-section so-contact-office" aria-labelledby="so-contact-office-title">
      <div className="so-public-container so-contact-row">
        <div className="so-contact-office__photo">
          <AboutImage {...OFFICE.image} />
        </div>
        <div className="so-contact-office__info">
          <h2 id="so-contact-office-title" className="so-contact-office__title">
            <span className="so-contact-office__pin" aria-hidden="true"><MapPin size={20} /></span>
            {OFFICE.title}
          </h2>
          <p className="so-contact-office__company">{C.companyName}</p>
          <address className="so-contact-office__address">
            {C.addressLines.map((line) => (
              <span key={line} className="d-block">{line}</span>
            ))}
          </address>
          <ul className="so-contact-office__actions" aria-label="Office location actions">
            {actions.map(({ label, href, icon: Icon }) => (
              <li key={label}>
                <a href={href} target="_blank" rel="noopener noreferrer" className="so-contact-office__action">
                  <span className="so-contact-office__action-icon" aria-hidden="true"><Icon size={18} /></span>
                  {label}
                  <span className="visually-hidden"> (opens in new tab)</span>
                </a>
              </li>
            ))}
          </ul>
        </div>
      </div>
    </section>
  );
}
