import { Check } from '../../components/icons';
import { Plant } from '../marketing/PlatformDashboardPreview';
import { PRIVACY } from './securityContent';

/** Purple folder of documents with a padlock and a green verification shield on a lavender blob (decorative). */
function PrivacyIllustration() {
  return (
    <div className="so-sec-privacy__art" aria-hidden="true">
      <svg className="so-sec-privacy__folder" viewBox="0 0 340 200" width="340" height="200">
        <defs>
          <linearGradient id="so-sec-folder" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0" stopColor="#9b6bff" />
            <stop offset="1" stopColor="#6a2fe0" />
          </linearGradient>
          <linearGradient id="so-sec-green" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0" stopColor="#3fcf73" />
            <stop offset="1" stopColor="#16a34a" />
          </linearGradient>
        </defs>
        <path d="M18 196C2 150 10 70 70 34 130-2 236 4 290 40c46 30 52 104 36 156z" fill="#efe7fe" />
        {/* back of the folder and its tab */}
        <path d="M96 52h52l12 12h74a12 12 0 0 1 12 12v104H96a12 12 0 0 1-12-12V64a12 12 0 0 1 12-12z" fill="#5b21c9" />
        {/* documents */}
        <rect x="116" y="22" width="112" height="120" rx="6" fill="#fff" transform="rotate(-4 172 82)" />
        <rect x="128" y="34" width="112" height="112" rx="6" fill="#f6f1ff" />
        <rect x="142" y="52" width="70" height="6" rx="3" fill="#d9c8fb" />
        <rect x="142" y="66" width="84" height="6" rx="3" fill="#e7ddfd" />
        <rect x="142" y="80" width="58" height="6" rx="3" fill="#e7ddfd" />
        {/* front of the folder */}
        <path d="M80 96h186a10 10 0 0 1 10 11l-8 76a12 12 0 0 1-12 11H90a12 12 0 0 1-12-11l-8-76a10 10 0 0 1 10-11z" fill="url(#so-sec-folder)" />
        {/* padlock */}
        <path d="M160 134v-10a14 14 0 0 1 28 0v10" fill="none" stroke="#f3ecff" strokeWidth="7" strokeLinecap="round" />
        <rect x="150" y="132" width="48" height="40" rx="8" fill="#fff" />
        <circle cx="174" cy="148" r="5" fill="#5b21c9" />
        <rect x="171.5" y="150" width="5" height="11" rx="2" fill="#5b21c9" />
        {/* verification shield */}
        <path d="M72 58 108 70v26c0 26-16 40-36 48-20-8-36-22-36-48V70z" fill="#fff" />
        <path d="M72 66 100 76v20c0 21-12 32-28 39-16-7-28-18-28-39V76z" fill="url(#so-sec-green)" />
        <path d="m60 99 9 9 17-17" fill="none" stroke="#fff" strokeWidth="6" strokeLinecap="round" strokeLinejoin="round" />
      </svg>
      <Plant className="so-sec-privacy__plant" />
    </div>
  );
}

/** FE-SEC-001 §6: "Data Privacy & Protection" — illustration, vertical rule, heading and four ticked statements. */
export function PrivacySection() {
  const p = PRIVACY;
  return (
    <section className="so-sec-privacy" aria-labelledby="so-sec-privacy-title">
      <div className="so-public-container so-sec-privacy__inner">
        <PrivacyIllustration />
        <div className="so-sec-privacy__copy">
          <h2 id="so-sec-privacy-title" className="so-sec-title">
            {p.titleLead} <span className="so-home-accent">{p.titleAccent}</span>
          </h2>
          <ul className="so-sec-list">
            {p.benefits.map((b) => (
              <li key={b}>
                <span className="so-sec-list__tick" aria-hidden="true"><Check size={11} strokeWidth={3} /></span>
                {b}
              </li>
            ))}
          </ul>
        </div>
      </div>
    </section>
  );
}
