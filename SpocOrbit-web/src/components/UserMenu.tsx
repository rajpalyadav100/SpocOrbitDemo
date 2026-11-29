import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { User, KeyRound, LogOut, ChevronDown, Mail } from './icons';
import { useAppDispatch, useAppSelector } from '../app/hooks';
import { logout } from '../features/auth/authSlice';
import { verificationStatusOf } from '../features/auth/verificationMessages';
import { VerificationStatusBadge } from './VerificationStatusBadge';

/** Initials for the avatar, derived from the signed-in email. */
function initials(email?: string | null): string {
  if (!email) return 'U';
  const name = email.split('@')[0];
  const parts = name.split(/[._-]+/).filter(Boolean);
  return (parts.length >= 2 ? parts[0][0] + parts[1][0] : name.slice(0, 2)).toUpperCase();
}

/** Avatar button that opens a dropdown: edit profile, change password, log out. */
export function UserMenu() {
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const user = useAppSelector((state) => state.auth.user);
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);

  // Close on outside click or Escape.
  useEffect(() => {
    if (!open) return;
    const onClick = (e: MouseEvent) => {
      if (ref.current && !ref.current.contains(e.target as Node)) setOpen(false);
    };
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && setOpen(false);
    document.addEventListener('mousedown', onClick);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('mousedown', onClick);
      document.removeEventListener('keydown', onKey);
    };
  }, [open]);

  const go = (path: string) => {
    setOpen(false);
    navigate(path);
  };

  const handleSignOut = () => {
    setOpen(false);
    void dispatch(logout());
    navigate('/login', { replace: true });
  };

  const email = user?.email ?? 'Signed in';
  const role = user?.roles?.[0] ?? 'Member';
  // AUTH-002 Screen 10: status from the backend account state held in the store.
  const emailStatus = user ? verificationStatusOf(user) : null;

  return (
    <div className="so-usermenu" ref={ref}>
      <button
        type="button"
        className="so-usermenu__trigger"
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
      >
        <span className="so-user__avatar">{initials(user?.email)}</span>
        <span className="so-user__meta">
          <span className="so-user__name d-block">{email}</span>
          <span className="so-user__role">{role}</span>
        </span>
        <ChevronDown className="so-usermenu__caret" size={16} />
      </button>

      {open && (
        <div className="so-menu" role="menu">
          <div className="so-menu__header">
            <span className="so-user__avatar so-user__avatar--lg">{initials(user?.email)}</span>
            <span className="so-menu__id">
              <span className="so-menu__name">{email}</span>
              <span className="so-user__role">{role}</span>
              {emailStatus ? <VerificationStatusBadge status={emailStatus} /> : null}
            </span>
          </div>

          {emailStatus && emailStatus !== 'verified' ? (
            <button type="button" className="so-menu__item" role="menuitem" onClick={() => go('/verify-email')}>
              <Mail size={17} />
              <span>Verify email</span>
            </button>
          ) : null}

          <button type="button" className="so-menu__item" role="menuitem" onClick={() => go('/settings/profile')}>
            <User size={17} />
            <span>Edit profile</span>
          </button>
          <button type="button" className="so-menu__item" role="menuitem" onClick={() => go('/settings/password')}>
            <KeyRound size={17} />
            <span>Change password</span>
          </button>

          <div className="so-menu__sep" />

          <button type="button" className="so-menu__item so-menu__item--danger" role="menuitem" onClick={handleSignOut}>
            <LogOut size={17} />
            <span>Log out</span>
          </button>
        </div>
      )}
    </div>
  );
}
