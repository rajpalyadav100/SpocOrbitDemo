/**
 * AUTH-002 "Open My Email": the inbox of a well-known webmail provider for the address's domain, otherwise
 * `mailto:` (opens the default mail app). Only the domain is used; the address is never sent anywhere.
 */
export interface InboxLink {
  href: string;
  /** True for a webmail inbox (opens in a new tab); false for the mailto fallback. */
  external: boolean;
}

const WEBMAIL: ReadonlyArray<readonly [domains: string[], href: string]> = [
  [['gmail.com', 'googlemail.com'], 'https://mail.google.com/mail/u/0/#inbox'],
  [['outlook.com', 'hotmail.com', 'live.com', 'msn.com'], 'https://outlook.live.com/mail/0/inbox'],
  [['yahoo.com', 'ymail.com'], 'https://mail.yahoo.com/'],
  [['icloud.com', 'me.com', 'mac.com'], 'https://www.icloud.com/mail'],
];

export function inboxLinkFor(email: string): InboxLink {
  const domain = email.trim().toLowerCase().split('@').pop() ?? '';
  const match = WEBMAIL.find(([domains]) => domains.includes(domain));
  return match ? { href: match[1], external: true } : { href: 'mailto:', external: false };
}
