import { api } from './client';
import type { ApiResponse } from '../types';
import type { ContactMessageReceipt, CreateContactMessageRequest } from '../types/contact';

/** FE-CONTACT-001: sends a Contact Us form message (anonymous; no organization scope). */
export async function createContactMessage(request: CreateContactMessageRequest): Promise<ContactMessageReceipt> {
  const { data } = await api.post<ApiResponse<ContactMessageReceipt>>('/v1/contact', request);
  return data.payload!;
}
