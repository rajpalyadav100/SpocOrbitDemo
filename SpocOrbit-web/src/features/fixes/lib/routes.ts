import type { ProblemSource } from '../../../types/problems';

// FE-FIX-001: route builders. Only ids, filters and rule codes ever go in a URL — never code, snippets or notes.

type Params = Record<string, string | number | undefined | null>;

const query = (params?: Params): string => {
  const qs = new URLSearchParams();
  Object.entries(params ?? {}).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') qs.set(k, String(v));
  });
  const s = qs.toString();
  return s ? `?${s}` : '';
};

export const fixCenterPath = (params?: Params): string => `/fix-center${query(params)}`;
export const fixGroupPath = (ruleCode: string, params?: Params): string =>
  `/fix-center/rules/${encodeURIComponent(ruleCode)}${query(params)}`;
export const problemFixPath = (source: ProblemSource, findingId: string): string => `/problems/${source}/${findingId}/fix`;

/** `ruleCode` is validated before it is used in an API call. GAP-02: hyphens allowed — On-Page rule codes look like `LINK-001`, `TECH-001`. */
export const isRuleCode = (v: string | undefined): v is string => !!v && /^[A-Z0-9_.-]{3,80}$/.test(v);
