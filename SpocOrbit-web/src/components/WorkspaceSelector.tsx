import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Buildings, Check, Plus, ChevronDown } from './icons';
import { useAppDispatch, useAppSelector } from '../app/hooks';
import { fetchOrganizations, selectOrganization } from '../features/organization/organizationSlice';
import { bootstrap } from '../features/auth/authSlice';

/** Dropdown to switch between the workspaces the user belongs to, or create a new one. */
export function WorkspaceSelector() {
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const orgs = useAppSelector((s) => s.organization.list);
  const activeId = useAppSelector((s) => s.auth.user?.organizationId);
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    void dispatch(fetchOrganizations());
  }, [dispatch]);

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

  const active = orgs.find((o) => o.id === activeId);

  const switchTo = async (id: string) => {
    if (id === activeId) {
      setOpen(false);
      return;
    }
    setBusy(true);
    try {
      await dispatch(selectOrganization(id)).unwrap();
      await dispatch(bootstrap()); // refresh session (new org + roles)
      setOpen(false);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="so-ws" ref={ref}>
      <button
        type="button"
        className="so-ws__trigger"
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
        disabled={busy}
      >
        <Buildings size={16} />
        <span className="so-ws__name">{active?.name ?? 'Workspace'}</span>
        <ChevronDown size={15} className="so-ws__caret" />
      </button>

      {open && (
        <div className="so-menu so-ws__menu" role="menu">
          <div className="so-menu__label">Workspaces</div>
          {orgs.map((o) => (
            <button
              key={o.id}
              type="button"
              className="so-menu__item"
              role="menuitem"
              onClick={() => switchTo(o.id)}
              disabled={busy}
            >
              <span className="so-ws__itemname">{o.name}</span>
              <span className="so-ws__role">{o.role}</span>
              {o.id === activeId ? <Check size={16} /> : <span style={{ width: 16 }} />}
            </button>
          ))}
          <div className="so-menu__sep" />
          <button
            type="button"
            className="so-menu__item"
            role="menuitem"
            onClick={() => {
              setOpen(false);
              navigate('/organizations/new');
            }}
          >
            <Plus size={16} />
            <span>Create workspace</span>
          </button>
        </div>
      )}
    </div>
  );
}
