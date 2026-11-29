import { api } from './client';
import type { ApiResponse } from '../types';
import type { Website } from '../types/website';

export async function listWebsites(includeArchived = false): Promise<Website[]> {
  const { data } = await api.get<ApiResponse<Website[]>>('/v1/websites', { params: { includeArchived } });
  return data.payload ?? [];
}

export async function createWebsite(name: string, url: string): Promise<Website> {
  const { data } = await api.post<ApiResponse<Website>>('/v1/websites', { name, url });
  return data.payload!;
}

export async function updateWebsite(id: string, patch: { name?: string; url?: string; status?: string; renderMode?: string }): Promise<Website> {
  const { data } = await api.patch<ApiResponse<Website>>(`/v1/websites/${id}`, patch);
  return data.payload!;
}

export async function archiveWebsite(id: string): Promise<void> {
  await api.post(`/v1/websites/${id}/archive`);
}

export async function deleteWebsite(id: string): Promise<void> {
  await api.delete(`/v1/websites/${id}`);
}

// ---- Ownership verification (DG-WEB-002) ----
import type { VerificationChallenge, VerificationStatus } from '../types/website';

export async function issueVerificationToken(id: string): Promise<VerificationChallenge> {
  const { data } = await api.post<ApiResponse<VerificationChallenge>>(`/v1/websites/${id}/verification/token`);
  return data.payload!;
}

export async function getVerificationStatus(id: string): Promise<VerificationStatus> {
  const { data } = await api.get<ApiResponse<VerificationStatus>>(`/v1/websites/${id}/verification`);
  return data.payload!;
}

export async function verifyWebsite(id: string): Promise<VerificationStatus> {
  const { data } = await api.post<ApiResponse<VerificationStatus>>(`/v1/websites/${id}/verify`);
  return data.payload!;
}

export async function revokeVerification(id: string): Promise<void> {
  await api.delete(`/v1/websites/${id}/verification`);
}
