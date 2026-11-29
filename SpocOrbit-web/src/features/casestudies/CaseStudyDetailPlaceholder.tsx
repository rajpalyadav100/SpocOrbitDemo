import { useParams } from 'react-router-dom';
import { PublicPlaceholderPage } from '../../routes/PublicPlaceholderPage';
import { findCaseStudy } from './caseStudyLib';

/**
 * FE-CASE-001: /case-studies/:slug. No case study detail story or content exists yet, so a known slug shows the study
 * title on the shared "coming soon" page and an unknown slug says so (never invented case study content).
 */
export function CaseStudyDetailPlaceholder() {
  const { slug } = useParams();
  return <PublicPlaceholderPage title={findCaseStudy(slug)?.title ?? 'Case study not found'} />;
}
