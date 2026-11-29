import type { FixRecommendation, ReviewMark } from '../../types/fixes';

export const FINDING_ID = '33333333-3333-3333-3333-333333333333';

export const markFixture = (over: Partial<ReviewMark> = {}): ReviewMark => ({
  markId: 'm1', state: 'MarkedForReview', note: 'Check with design', markedBy: { userId: 'u1', displayName: 'Priya Shah' },
  markedAt: '2026-11-01T00:00:00Z', assignee: { userId: 'u2', displayName: 'Arjun Mehta' }, clearedBy: null, clearedAt: null,
  callerCanClear: true, eTag: 'etag-1', ...over,
});

export const fixFixture = (over: Partial<FixRecommendation> = {}): FixRecommendation => ({
  id: 'rec1', websiteId: 'w1', source: 'Accessibility', findingId: FINDING_ID, ruleCode: 'A11Y_IMAGE_ALT', fixKind: 'CodeSnippet',
  confidence: 'Medium', requiresManualReview: false, guidance: '', codeBefore: null, codeAfter: null, generatedBy: 'template',
  status: 'Suggested', generatedAt: '2026-11-01T00:00:00Z', updatedAt: '2026-11-01T00:00:00Z',
  templateKey: 'a11y.image-alt', templateVersion: 1, fixType: 'CodeChange', confidenceScore: 60, confidenceBand: 'Medium',
  confidenceFactors: [{ code: 'exact', effect: 10, text: 'We found the exact elements on the page' }],
  reviewRequirement: 'Recommended', reviewReasons: [{ code: 'meaning', text: 'Only a person can judge what the image shows' }],
  presentation: 'ReviewBeforeUse', reviewWarning: 'Check that the text describes the image.',
  problem: {
    title: 'Images have alternative text', severity: 'Error', changeStatus: 'New', websiteName: 'Example Store',
    url: 'https://example.com/checkout', description: 'Some images have no alt text.',
  },
  impact: 'People who use screen readers miss what the image shows.',
  evidence: { type: 'a11y.v1', elementCount: 3, summary: '3 images without alt text' },
  steps: ['Add an alt attribute to each image.'],
  codeExamples: [{
    id: 'e1', label: 'Element 1', language: 'html', before: '<img src="a.png">', beforeTruncated: false,
    after: '<img src="a.png" alt="[Describe the image]">', notes: null,
    placeholders: [{ token: '[Describe the image]', hint: 'What the image shows' }], targetSelector: 'img.hero',
  }],
  beforeAfterMetadata: {}, references: [{ title: 'How to fix this', url: 'https://dequeuniversity.com/rules/axe/image-alt' }],
  otherElementsCount: 0, otherElementSelectors: [], reviewMark: null, isCurrent: true, disclaimer: null, ...over,
});
