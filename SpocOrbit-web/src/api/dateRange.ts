const DAY_MS = 86_400_000;

/** "Last N days" as the backend's `from`/`to` (UTC instants). Shared by the audit monitoring, notification and retention clients. */
export const rangeToDates = (days: number | undefined, now = Date.now()): { from?: string; to?: string } =>
  days ? { from: new Date(now - days * DAY_MS).toISOString(), to: new Date(now).toISOString() } : {};

/** `pageNumber` becomes the backend's `page`. */
export const paging = <T extends { pageNumber: number; pageSize: number }>(p: T): Record<string, unknown> => {
  const { pageNumber, pageSize, ...rest } = p;
  return { page: pageNumber, pageSize, ...rest };
};

/** Empty values are dropped so they are not sent as `search=`. */
export const clean = (o: Record<string, unknown>): Record<string, unknown> =>
  Object.fromEntries(Object.entries(o).filter(([, v]) => v !== '' && v !== undefined && v !== null));
