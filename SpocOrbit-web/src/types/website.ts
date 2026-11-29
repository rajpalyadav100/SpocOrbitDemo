export type WebsiteStatus = 'Active' | 'Paused' | 'Archived';
export type WebsiteVerificationStatus = 'Pending' | 'Verified' | 'Failed';
export type WebsiteRenderMode = 'Http' | 'JavaScript';

export interface Website {
  id: string;
  name: string;
  url: string;
  status: WebsiteStatus;
  verificationStatus: WebsiteVerificationStatus;
  renderMode: WebsiteRenderMode;
  createdAt: string;
  updatedAt: string;
}

export interface VerificationChallenge {
  method: string;
  metaName: string;
  token: string;
  metaTag: string;
  expiresAt: string;
}

export interface VerificationStatus {
  websiteId: string;
  websiteVerificationStatus: WebsiteVerificationStatus;
  challengeStatus: string | null;
  method: string;
  metaName: string;
  attempts: number;
  expiresAt: string | null;
  verifiedAt: string | null;
}
