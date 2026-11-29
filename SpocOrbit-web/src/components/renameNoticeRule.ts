export const NOTICE_DAYS = 14;

/** Pure rule: shown until dismissed or NOTICE_DAYS after it was first shown. */
export function shouldShowNotice(firstSeen: number | null, dismissed: boolean, now: number): boolean {
  if (dismissed) return false;
  if (firstSeen === null) return true;
  return now - firstSeen < NOTICE_DAYS * 24 * 60 * 60 * 1000;
}
