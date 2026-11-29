/** The API's uniform envelope. Mirrors the backend ApiResponse<T>. */
export interface ApiResponse<T> {
  success: boolean;
  payload?: T;
  message?: string;
  errors?: Record<string, string[]>;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface PagedRequest {
  page?: number;
  pageSize?: number;
  searchText?: string;
}

/** Roles the platform recognises. Extended per ticket as authorization lands. */
export type UserRole = 'Owner' | 'Admin' | 'Member';
