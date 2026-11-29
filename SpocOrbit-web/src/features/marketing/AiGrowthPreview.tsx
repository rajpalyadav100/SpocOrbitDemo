import { Send, Sparkles } from '../../components/icons';
import { MarketingPreviewFrame } from './MarketingPreviewFrame';
import { AI_PREVIEW } from './aiGrowthContent';

/** FE-MKT-003 §2: assistant robot (headset, visor face, waving arm, logo badge). Decorative inline SVG. */
function AssistantRobot() {
  return (
    <svg className="so-mkt-ai-chat__robot" viewBox="0 0 96 104" width="96" height="104">
      {/* antenna */}
      <line x1="48" y1="6" x2="48" y2="16" className="so-mkt-ai-bot__line" />
      <circle cx="48" cy="6" r="4" className="so-mkt-ai-bot__accent" />
      {/* headset */}
      <path d="M16 40a32 30 0 0 1 64 0" className="so-mkt-ai-bot__band" />
      <rect x="9" y="34" width="12" height="22" rx="6" className="so-mkt-ai-bot__accent" />
      <rect x="75" y="34" width="12" height="22" rx="6" className="so-mkt-ai-bot__accent" />
      {/* head + visor */}
      <rect x="18" y="16" width="60" height="48" rx="20" className="so-mkt-ai-bot__shell" />
      <rect x="25" y="25" width="46" height="31" rx="14" className="so-mkt-ai-bot__visor" />
      <ellipse cx="38" cy="38" rx="4.5" ry="5.5" className="so-mkt-ai-bot__eye" />
      <ellipse cx="58" cy="38" rx="4.5" ry="5.5" className="so-mkt-ai-bot__eye" />
      <path d="M41 47q7 5 14 0" className="so-mkt-ai-bot__smile" />
      {/* body */}
      <path d="M30 70q18-8 36 0l4 26q-22 8-44 0z" className="so-mkt-ai-bot__shell" />
      <circle cx="48" cy="83" r="8" className="so-mkt-ai-bot__accent" />
      <path d="M44 83l2.5 2.5L52 80" className="so-mkt-ai-bot__badge" />
      {/* waving arm */}
      <path d="M68 74q12-4 16-18" className="so-mkt-ai-bot__arm" />
      <circle cx="85" cy="53" r="5" className="so-mkt-ai-bot__shell" />
      {/* resting arm */}
      <path d="M28 74q-8 6-8 16" className="so-mkt-ai-bot__arm" />
    </svg>
  );
}

/**
 * FE-MKT-003 §2: static "AI Growth Manager" assistant illustration in the hero: greeting, four quick actions and
 * a chat bar. Visual only: nothing is focusable, no request is sent and no answer is generated.
 */
export function AiGrowthPreview() {
  const p = AI_PREVIEW;
  return (
    <MarketingPreviewFrame
      label="Illustrative AI Growth Manager assistant with sample quick actions"
      menu={p.menu}
      activeIndex={p.activeMenuIndex}
      title={p.title}
      site={p.subtitle}
      headAction={
        <span className="so-mkt-preview__badge">
          <Sparkles size={11} /> {p.badge}
        </span>
      }
    >
      <div className="so-mkt-ai-chat">
        <div className="so-mkt-ai-chat__greeting">
          <AssistantRobot />
          <p className="so-mkt-ai-chat__bubble">{p.message}</p>
        </div>
        <ul className="so-mkt-ai-chat__actions">
          {p.actions.map(({ label, icon: Icon }) => (
            <li key={label} className="so-mkt-ai-chat__action">
              <Icon size={18} className="so-mkt-ai-chat__action-icon" />
              {label}
            </li>
          ))}
        </ul>
        <div className="so-mkt-ai-chat__input">
          <span className="so-mkt-ai-chat__placeholder">{p.placeholder}</span>
          <span className="so-mkt-ai-chat__send"><Send size={12} /></span>
        </div>
      </div>
    </MarketingPreviewFrame>
  );
}
