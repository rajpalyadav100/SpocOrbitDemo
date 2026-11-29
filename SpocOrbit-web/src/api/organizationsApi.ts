import { api } from './client';
import type { ApiResponse, AuthUser } from '../types';
import type { OrganizationSummary, OrganizationDetail, MemberSummary } from '../types/organization';

export async function listOrganizations(): Promise<OrganizationSummary[]> {
  const { data } = await api.get<ApiResponse<OrganizationSummary[]>>('/v1/organizations');
  return data.payload ?? [];
}

export async function currentOrganization(): Promise<OrganizationDetail> {
  const { data } = await api.get<ApiResponse<OrganizationDetail>>('/v1/organizations/current');
  return data.payload!;
}

/** Creates a workspace and switches the session to it (API re-issues cookies). */
export async function createOrganization(name: string): Promise<AuthUser> {
  const { data } = await api.post<ApiResponse<AuthUser>>('/v1/organizations', { name });
  return data.payload!;
}

/** Switches the active workspace; the API re-issues the session cookies. */
export async function selectOrganization(id: string): Promise<AuthUser> {
  const { data } = await api.post<ApiResponse<AuthUser>>(`/v1/organizations/${id}/select`);
  return data.payload!;
}

export async function listMembers(orgId: string): Promise<MemberSummary[]> {
  const { data } = await api.get<ApiResponse<MemberSummary[]>>(`/v1/organizations/${orgId}/members`);
  return data.payload ?? [];
}

export async function addMember(orgId: string, email: string, role: string): Promise<MemberSummary> {
  const { data } = await api.post<ApiResponse<MemberSummary>>(`/v1/organizations/${orgId}/members`, { email, role });
  return data.payload!;
}

export async function updateMemberRole(orgId: string, userId: string, role: string): Promise<void> {
  await api.patch(`/v1/organizations/${orgId}/members/${userId}`, { role });
}

export async function removeMember(orgId: string, userId: string): Promise<void> {
  await api.delete(`/v1/organizations/${orgId}/members/${userId}`);
}
