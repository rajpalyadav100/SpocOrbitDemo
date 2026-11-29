import { describe, expect, it } from 'vitest';
import { inboxLinkFor } from './openInbox';

// AUTH-002: Open My Email destination.
describe('inboxLinkFor', () => {
  it('opens the webmail inbox for a known provider', () => {
    expect(inboxLinkFor('Rajpal@Gmail.com')).toEqual({ href: 'https://mail.google.com/mail/u/0/#inbox', external: true });
  });

  it('falls back to mailto for any other domain', () => {
    expect(inboxLinkFor('rajpal.yadav@spocdev.com')).toEqual({ href: 'mailto:', external: false });
  });
});
