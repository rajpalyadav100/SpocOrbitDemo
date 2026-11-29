import { useState } from 'react';
import { Dialog } from '../components/Dialog';
import { Button } from '../components/Button';
import { ALL_OPTIONAL_COOKIES, NO_OPTIONAL_COOKIES, closeCookiePreferences, getConsent, saveConsent } from './cookieConsent';
import type { CookieChoices, OptionalCookieCategory } from './cookieConsent';

/** Category names and descriptions: the approved Cookie Policy §3 wording (no new legal text). */
const ESSENTIAL = {
  name: 'Essential Cookies',
  description: 'Required for the platform to function (e.g., login, security, session).',
};
const OPTIONAL: { key: OptionalCookieCategory; name: string; description: string }[] = [
  { key: 'performance', name: 'Performance Cookies', description: 'Help us understand how users interact with the platform (e.g., page views, usage analytics).' },
  { key: 'functional', name: 'Functional Cookies', description: 'Remember your preferences (e.g., language, region, settings).' },
  { key: 'marketing', name: 'Marketing Cookies', description: 'Used to deliver relevant content and marketing (e.g., ad performance, remarketing) where permitted.' },
];

/**
 * FE-LEGAL-003: the one cookie preference center. Opens with the saved choices; Essential is always on and cannot be
 * changed; Performance, Functional and Marketing are opt-in switches. Every action persists through cookieConsent.ts.
 */
export function CookiePreferenceCenter() {
  // Mounted only while open, so each opening starts from the saved choices.
  const [draft, setDraft] = useState<CookieChoices>(getConsent);

  const commit = (choices: CookieChoices) => {
    saveConsent(choices);
    closeCookiePreferences();
  };

  return (
    <Dialog title="Cookie Preferences" onClose={closeCookiePreferences} className="so-cookie-center" showClose>
      <p className="so-cookie-center__intro">
        Choose which non-essential cookies you allow. You can change these choices at any time.
      </p>
      <ul className="so-cookie-center__list">
        <li className="so-cookie-center__row">
          <div className="so-cookie-center__copy">
            <label htmlFor="so-cookie-essential" className="so-cookie-center__name">{ESSENTIAL.name}</label>
            <p id="so-cookie-essential-desc" className="so-cookie-center__desc">{ESSENTIAL.description}</p>
          </div>
          <div className="so-cookie-center__control">
            <span className="so-cookie-center__always">Always active</span>
            <input
              id="so-cookie-essential"
              type="checkbox"
              role="switch"
              className="so-cookie-center__switch"
              checked
              disabled
              aria-describedby="so-cookie-essential-desc"
              readOnly
            />
          </div>
        </li>
        {OPTIONAL.map((c) => {
          const id = `so-cookie-${c.key}`;
          return (
            <li key={c.key} className="so-cookie-center__row">
              <div className="so-cookie-center__copy">
                <label htmlFor={id} className="so-cookie-center__name">{c.name}</label>
                <p id={`${id}-desc`} className="so-cookie-center__desc">{c.description}</p>
              </div>
              <input
                id={id}
                type="checkbox"
                role="switch"
                className="so-cookie-center__switch"
                checked={draft[c.key]}
                aria-describedby={`${id}-desc`}
                onChange={(e) => setDraft((d) => ({ ...d, [c.key]: e.target.checked }))}
              />
            </li>
          );
        })}
      </ul>
      <div className="so-dialog__foot so-cookie-center__foot">
        <Button type="button" onClick={() => commit(NO_OPTIONAL_COOKIES)}>Reject non-essential</Button>
        <Button type="button" onClick={() => commit(ALL_OPTIONAL_COOKIES)}>Accept all</Button>
        <Button type="button" variant="primary" onClick={() => commit(draft)}>Save preferences</Button>
      </div>
    </Dialog>
  );
}
