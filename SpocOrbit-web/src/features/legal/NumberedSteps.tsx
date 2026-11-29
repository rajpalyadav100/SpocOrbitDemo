/** FE-LEGAL-004: one numbered step; `emphasis` is a phrase of `text` shown bold and linked (e.g. the support mailbox). */
export interface PolicyStep {
  text: string;
  emphasis?: { text: string; href: string };
}

function renderStep({ text, emphasis }: PolicyStep) {
  if (!emphasis || !text.includes(emphasis.text)) return text;
  const [before, ...rest] = text.split(emphasis.text);
  const strong = <strong>{emphasis.text}</strong>;
  return (
    <>
      {before}
      {emphasis.href ? <a href={emphasis.href} className="so-policy-steps__link">{strong}</a> : strong}
      {rest.join(emphasis.text)}
    </>
  );
}

/** FE-LEGAL-004 §3: ordered process steps with filled purple number circles (an `<ol>`, so the order is announced). */
export function NumberedSteps({ steps, ariaLabel }: { steps: readonly PolicyStep[]; ariaLabel: string }) {
  return (
    <ol className="so-policy-steps" aria-label={ariaLabel}>
      {steps.map((s, i) => (
        <li key={s.text} className="so-policy-steps__item">
          <span className="so-policy-steps__num" aria-hidden="true">{i + 1}</span>
          <span>{renderStep(s)}</span>
        </li>
      ))}
    </ol>
  );
}
