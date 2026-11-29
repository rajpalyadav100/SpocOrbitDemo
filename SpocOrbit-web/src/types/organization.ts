/** A workspace the current user belongs to, with their role in it. */
export interface OrganizationSummary {
  id: string;
  name: string;
  slug: string;
  role: 'Owner' | 'Admin' | 'Member';
}

export interface OrganizationDetail {
  id: string;
  name: string;
  slug: string;
}

/** A member row for the members screen. */
export interface MemberSummary {
  userId: string;
  email: string;
  displayName?: string;
  role: 'Owner' | 'Admin' | 'Member';
}
