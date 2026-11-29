import { useEffect, useState } from 'react';
import { useAppSelector } from '../../../app/hooks';
import { listMembers } from '../../../api/organizationsApi';

// FE-ON-011: organization members as assignee options. Loaded only when the backend says assignees are supported; a failed load leaves the list empty (the field stays optional).

export function useAssignees(enabled: boolean): Array<{ value: string; label: string }> {
  const orgId = useAppSelector((s) => s.auth.user?.organizationId ?? '');
  const [options, setOptions] = useState<Array<{ value: string; label: string }>>([]);

  useEffect(() => {
    if (!enabled || !orgId) return;
    let cancelled = false;
    listMembers(orgId)
      .then((m) => { if (!cancelled) setOptions(m.map((x) => ({ value: x.userId, label: x.displayName || x.email }))); })
      .catch(() => { if (!cancelled) setOptions([]); });
    return () => { cancelled = true; };
  }, [enabled, orgId]);

  return options;
}
