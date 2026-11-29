import type { TemplateThumb } from './seoReportingContent';

/** Decorative thumbnail of each template (title bars, plus a trend line / donut and bars / bars). */
function Thumb({ kind }: { kind: TemplateThumb }) {
  return (
    <svg className="so-mkt-template__thumb" viewBox="0 0 120 80" width="120" height="80" aria-hidden="true">
      <rect x="10" y="8" width="44" height="4" rx="2" className="so-mkt-template__bar-strong" />
      <rect x="10" y="16" width="70" height="3" rx="1.5" className="so-mkt-template__bar" />
      {kind === 'trend' && (
        <>
          {[28, 36, 44].map((y) => <rect key={y} x="10" y={y} width="100" height="2" rx="1" className="so-mkt-template__bar" />)}
          <polygon points="10,72 26,64 42,66 58,58 74,56 90,48 110,40 110,72" className="so-mkt-template__fill" />
          <polyline points="10,68 26,62 42,64 58,56 74,54 90,46 110,38" className="so-mkt-template__line" />
          {[[26, 62], [58, 56], [90, 46], [110, 38]].map(([x, y]) => <circle key={x} cx={x} cy={y} r="2.4" className="so-mkt-template__dot" />)}
        </>
      )}
      {kind === 'client' && (
        <>
          <circle cx="30" cy="52" r="13" className="so-mkt-template__ring" />
          {[[60, 56, 14], [72, 50, 20], [84, 44, 26], [96, 38, 32]].map(([x, y, h]) => (
            <rect key={x} x={x} y={y} width="8" height={h} rx="1.5" className="so-mkt-template__col" />
          ))}
        </>
      )}
      {kind === 'summary' && (
        <>
          {[28, 36].map((y) => <rect key={y} x="10" y={y} width="100" height="2" rx="1" className="so-mkt-template__bar" />)}
          {[[64, 58, 12], [76, 52, 18], [88, 46, 24], [100, 40, 30]].map(([x, y, h]) => (
            <rect key={x} x={x} y={y} width="8" height={h} rx="1.5" className="so-mkt-template__col" />
          ))}
        </>
      )}
    </svg>
  );
}

/**
 * FE-MKT-005 §5: one report template preview (thumbnail and name). Display only — no template action.
 * A trailing "(…)" qualifier sits on its own line in regular weight, as in the reference ("Client Report / (White-Label)").
 */
export function ReportTemplateCard({ name, thumb }: { name: string; thumb: TemplateThumb }) {
  const split = name.indexOf(' (');
  return (
    <article className="so-mkt-template">
      <div className="so-mkt-template__preview">
        <Thumb kind={thumb} />
      </div>
      <h3 className="so-mkt-template__name">
        {split > 0 ? (
          <>
            {name.slice(0, split)}{' '}
            <span className="so-mkt-template__qualifier">{name.slice(split + 1)}</span>
          </>
        ) : name}
      </h3>
    </article>
  );
}
