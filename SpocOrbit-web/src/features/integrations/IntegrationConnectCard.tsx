import { useState } from 'react';
import { CONTACT_PATH, LOGIN_PATH } from '../../components/publicNav';
import { useSignedIn } from '../home/useSignedIn';
import { ConnectionStatusPill } from './ConnectionStatusPill';
import type { IntegrationItem } from './integrationsContent';

/**
 * FE-INT-001 §4: integration card (official logo, name, description, Connect action).
 * Connect opens the provider's existing in-app connection flow (`appPath`): directly when signed in, via login (which
 * returns to `appPath`) when signed out. Providers without a flow go to Contact. Never shows a connection it cannot confirm.
 */
export function IntegrationConnectCard({ name, description, logo, appPath }: IntegrationItem) {
  const signedIn = useSignedIn();
  const [failed, setFailed] = useState(false);
  const to = !appPath ? CONTACT_PATH : signedIn ? appPath : LOGIN_PATH;
  const state = appPath && !signedIn ? { from: { pathname: appPath } } : undefined;
  return (
    <article className="so-int-card">
      <span className="so-int-card__logo-wrap">
        {!failed && (
          <img
            className="so-int-card__logo"
            src={logo}
            alt=""
            width={40}
            height={40}
            loading="lazy"
            decoding="async"
            onError={() => setFailed(true)}
          />
        )}
      </span>
      <h3 className="so-int-card__name">{name}</h3>
      <p className="so-int-card__description">{description}</p>
      <ConnectionStatusPill name={name} status="connect" to={to} state={state} />
    </article>
  );
}
