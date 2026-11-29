import type { Problem } from '../../../types/problems';
import { changeLabel, sourceLabel } from './labels';

// FE-ON-016 (Problems redesign): client-side CSV of rows already loaded on screen. No new API; the server has no problems export.

const HEADERS = ['Severity', 'Problem', 'Rule code', 'Category', 'Website', 'Page URL', 'Change', 'Status', 'Occurrences', 'First seen', 'Last seen'];

/** Quotes a cell and neutralises spreadsheet formulas (a leading = + - @ would run when opened in Excel). */
export function csvCell(value: unknown): string {
  let s = value === null || value === undefined ? '' : String(value);
  if (/^[=+\-@\t\r]/.test(s)) s = `'${s}`;
  return /[",\r\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
}

export function problemsToCsv(items: Problem[], titleOf: (p: Problem) => string): string {
  const rows = items.map((p) => [
    p.severity, titleOf(p), p.ruleCode, sourceLabel(p.source), p.websiteName, p.url,
    p.changeStatus ? changeLabel(p.changeStatus) : '', p.status, p.occurrences ?? 1, p.firstSeenAt, p.lastSeenAt,
  ]);
  return [HEADERS, ...rows].map((r) => r.map(csvCell).join(',')).join('\r\n');
}

export function downloadCsv(filename: string, csv: string): void {
  const url = URL.createObjectURL(new Blob(['﻿', csv], { type: 'text/csv;charset=utf-8' }));
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}
