import { useEffect, useState, type FormEvent } from 'react';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import {
  fetchMembers,
  addMember,
  changeMemberRole,
  removeMember,
} from './organizationSlice';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Field } from '../../components/Field';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { ChevronDown, House, Plus, Trash2, User, Users } from '../../components/icons';
import { DASHBOARD_PATH } from '../../routes/paths';

const ROLES = ['Member', 'Admin', 'Owner'];

/** FE-UI-015: presentation only — initials for the avatar tile. */
function initialsOf(name: string): string {
  const parts = name.split('@')[0].split(/[\s._-]+/).filter(Boolean);
  const letters = parts.length > 1 ? parts[0][0] + parts[parts.length - 1][0] : (parts[0] ?? '?').slice(0, 2);
  return letters.toUpperCase();
}

/** Members of the active workspace. Owners/Admins can add and remove; only Owners change roles. */
export function MembersPage() {
  const dispatch = useAppDispatch();
  const orgId = useAppSelector((s) => s.auth.user?.organizationId ?? '');
  const myRoles = useAppSelector((s) => s.auth.user?.roles ?? []);
  const members = useAppSelector((s) => s.organization.members);
  const status = useAppSelector((s) => s.organization.membersStatus);
  const error = useAppSelector((s) => s.organization.error);

  const isOwner = myRoles.includes('Owner');
  const canManage = isOwner || myRoles.includes('Admin');

  const [email, setEmail] = useState('');
  const [role, setRole] = useState('Member');
  const [formError, setFormError] = useState<string | null>(null);

  useEffect(() => {
    if (orgId) void dispatch(fetchMembers(orgId));
  }, [dispatch, orgId]);

  const onAdd = async (e: FormEvent) => {
    e.preventDefault();
    setFormError(null);
    try {
      await dispatch(addMember({ orgId, email: email.trim(), role })).unwrap();
      setEmail('');
      setRole('Member');
    } catch (message) {
      setFormError(typeof message === 'string' ? message : 'Could not add member.');
    }
  };

  const forbidden = status === 'error' && !members.length;

  return (
    <div className="so-mbr">
      <div className="so-prob-crumbs">
        <House size={16} />
        <Breadcrumbs items={[{ label: 'Dashboard', to: DASHBOARD_PATH }, { label: 'Account' }, { label: 'Members' }]} />
      </div>
      <PageHeader icon={<Users size={26} />} title="Members" description="People with access to this workspace and their roles." />

      {forbidden ? (
        <Card>
          <Alert variant="error">{error ?? "You don't have access to this workspace's members."}</Alert>
        </Card>
      ) : (
        <>
          {canManage && (
            <Card>
              <h3 className="so-card__title">Add a member</h3>
              {formError ? <Alert variant="error">{formError}</Alert> : null}
              <form onSubmit={onAdd} className="so-member-form" noValidate>
                <Field
                  label="Email"
                  name="email"
                  type="email"
                  placeholder="teammate@company.com"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                />
                <div className="mb-3">
                  <label htmlFor="role" className="so-label d-block">Role</label>
                  <span className="so-mbr__select">
                    <User size={18} className="so-mbr__select-icon" aria-hidden="true" />
                    <select id="role" className="so-field" value={role} onChange={(e) => setRole(e.target.value)}>
                      {ROLES.map((r) => <option key={r} value={r}>{r}</option>)}
                    </select>
                    <ChevronDown size={18} className="so-mbr__select-caret" aria-hidden="true" />
                  </span>
                </div>
                <Button variant="primary" type="submit"><Plus size={18} aria-hidden="true" />Add member</Button>
              </form>
              <p className="so-text-muted so-small mb-0">The person must already have an account.</p>
            </Card>
          )}

          <Card>
            <h3 className="so-card__title so-mbr__title">
              <span className="so-mbr__title-icon" aria-hidden="true"><Users size={18} /></span>Team ({members.length})
            </h3>
            {status === 'loading' && <p className="so-text-muted mb-0">Loading members…</p>}
            <div className="so-table-scroll">
            <table className="so-table" aria-label="Team members">
              <thead>
                <tr><th scope="col">Member</th><th scope="col">Role</th>{canManage && <th scope="col" aria-label="Actions" />}</tr>
              </thead>
              <tbody>
                {members.map((m) => (
                  <tr key={m.userId}>
                    <td>
                      <div className="so-mbr__member">
                        <span className="so-mbr__avatar" aria-hidden="true">{initialsOf(m.displayName ?? m.email)}</span>
                        <div>
                          <div className="so-member__name">{m.displayName ?? m.email}</div>
                          <div className="so-text-muted so-small">{m.email}</div>
                        </div>
                      </div>
                    </td>
                    <td>
                      {isOwner ? (
                        <span className="so-mbr__select so-mbr__select--inline">
                          <select
                            className="so-field so-field--inline"
                            aria-label={`Role for ${m.displayName ?? m.email}`}
                            value={m.role}
                            onChange={(e) => dispatch(changeMemberRole({ orgId, userId: m.userId, role: e.target.value }))}
                          >
                            {ROLES.map((r) => <option key={r} value={r}>{r}</option>)}
                          </select>
                          <ChevronDown size={16} className="so-mbr__select-caret" aria-hidden="true" />
                        </span>
                      ) : (
                        <span className={`so-badge so-badge--${m.role.toLowerCase()}`}>{m.role}</span>
                      )}
                    </td>
                    {canManage && (
                      <td className="so-table__actions">
                        <button
                          type="button"
                          className="so-btn so-btn--ghost so-btn--sm so-mbr__remove"
                          aria-label={`Remove ${m.displayName ?? m.email}`}
                          onClick={() => dispatch(removeMember({ orgId, userId: m.userId }))}
                        >
                          <Trash2 size={16} aria-hidden="true" />
                          Remove
                        </button>
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
            </div>
          </Card>
        </>
      )}
    </div>
  );
}
