// FE-ON-009: fixtures in the real BE-ON-009 shapes (StructuredDataModels.cs). Imported by tests only.
import type { SdEntity, SdEntityDetail, SdIssue, SdIssueDetail, SdPage, SdSummary } from '../../../types/structuredData';
import { AUDIT } from '../pageFacts/pageFacts.fixtures';

export { paged } from '../metadata/metadata.fixtures';

export const ISSUE = '77777777-7777-4777-8777-777777777777';
export const ENTITY = '99999999-9999-4999-8999-999999999999';
export const CPAGE = '55555555-5555-4555-8555-555555555555';
const WID = '11111111-1111-4111-8111-111111111111';

export const summary = (over: Partial<SdSummary> = {}): SdSummary => ({
  websiteId: WID, auditId: AUDIT, status: 'Completed', evaluatedAt: '2026-11-12T09:24:00Z', validatorVersion: 'v1.0.0', ruleSetVersion: '1.0.0',
  pagesAnalyzed: 10248, pagesWithStructuredData: 7362, pagesWithoutStructuredData: 2886, totalEntities: 24891, validEntities: 21963, invalidEntities: 1182,
  warningEntities: 1746, notValidatedEntities: 0, totalIssues: 406, failedPages: 0,
  schemaTypes: [{ key: 'Product', label: 'Product', count: 4229 }, { key: 'Article', label: 'Article', count: 3992 }],
  validation: [{ key: 'Valid', label: 'Valid', count: 21963 }, { key: 'Invalid', label: 'Invalid', count: 1182 }, { key: 'Warning', label: 'Warning', count: 1746 }],
  sources: [{ source: 'SpocOrbit validator', version: 'v1.0.0', entities: 24891 }],
  insights: [{ level: 'Success', message: '7,362 pages contain valid structured data.' }, { level: 'Warning', message: '1,182 entities have validation errors.' }],
  disclaimer: 'Validation results do not guarantee a Google rich result.',
  ...over,
});

export const issue = (over: Partial<SdIssue> = {}): SdIssue => ({
  id: ISSUE, ruleCode: 'SD-002', ruleName: 'Missing Required Property', schemaType: 'Article', category: 'Property', severity: 'Warning', ruleVersion: 'v1.0.0',
  validatorVersion: 'v1.0.0', affectedPages: 296, occurrences: 300, status: 'Open', exampleEvidence: '"headline" is missing',
  recommendation: 'Add the required property for the detected schema type.', firstDetectedAt: '2026-11-11T18:40:00Z', lastDetectedAt: '2026-11-12T09:24:00Z',
  ...over,
});

export const issueDetail = (over: Partial<SdIssueDetail> = {}): SdIssueDetail => ({
  issue: issue(), auditId: AUDIT, description: 'A required property for the detected schema type is missing.', recommendation: 'Add the required property for the detected schema type.',
  validationSource: 'SpocOrbit validator', validatorVersion: 'v1.0.0', totalOccurrences: 300,
  affectedPages: [{ crawlPageId: CPAGE, url: 'https://demo.spocorbit.com/blog/a', property: 'headline', message: 'Missing "headline"', evidence: null }],
  sourceSnippet: '{\n  "@type": "Article"\n}', evaluatedAt: '2026-11-12T09:24:00Z',
  history: [{ auditId: AUDIT, evaluatedAt: '2026-11-12T09:24:00Z', affectedPages: 296, status: 'Open' }],
  ...over,
});

export const page = (over: Partial<SdPage> = {}): SdPage => ({
  crawlPageId: CPAGE, url: 'https://demo.spocorbit.com/blog/a', entityCount: 2, schemaTypes: ['Article'], parsingStatus: 'Valid', validationStatus: 'Warning', issueCount: 1,
  lastCrawledAt: '2026-11-12T09:20:00Z', ...over,
});

export const entity = (over: Partial<SdEntity> = {}): SdEntity => ({
  id: ENTITY, crawlPageId: CPAGE, pageUrl: 'https://demo.spocorbit.com/products/wireless-headphones', schemaType: 'Product', entityName: 'Wireless Headphones',
  sourceFormat: 'JsonLd', parsingStatus: 'Valid', validationStatus: 'Warning', richResultEligibility: 'Unknown', validatorVersion: 'v1.0.0', detectedAt: '2026-11-12T09:20:00Z', issueCount: 1,
  ...over,
});

export const entityDetail = (over: Partial<SdEntityDetail> = {}): SdEntityDetail => ({
  entity: entity(), auditId: AUDIT, originalType: 'Product', typeSupport: 'Supported', entityIdentifier: null,
  normalizedData: { '@type': 'Product', name: 'Wireless Headphones' }, rawData: null, parsingIssues: [],
  properties: [
    { property: 'name', value: 'Wireless Headphones', status: 'Valid', message: 'Property accepted' },
    { property: 'offers', value: null, status: 'Warning', message: 'Recommended property missing' },
  ],
  errors: [], warnings: [], validationSource: 'SpocOrbit validator', disclaimer: 'Not a guarantee of a Google rich result.', auditRun: { auditId: AUDIT },
  ...over,
});
