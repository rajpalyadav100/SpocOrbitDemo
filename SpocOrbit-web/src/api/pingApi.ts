import { api } from './client';
import type { ApiResponse } from '../types';

export interface PingResponse {
  message: string;
  serverTimeUtc: string;
}

/** Foundation smoke-test call proving the web app can reach the API. */
export async function ping(name?: string): Promise<PingResponse> {
  const { data } = await api.get<ApiResponse<PingResponse>>('/v1/ping', {
    params: name ? { name } : undefined,
  });
  return data.payload!;
}
