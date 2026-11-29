import { useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { SESSION_EXPIRED_EVENT } from '../api/client';
import { useAppDispatch } from '../app/hooks';
import { clearSession } from '../features/auth/authSlice';

/** Listens for the api client's session-expired broadcast and returns the user to sign-in. */
export function useSessionExpiry(): void {
  const dispatch = useAppDispatch();
  const navigate = useNavigate();

  useEffect(() => {
    const handler = () => {
      dispatch(clearSession());
      navigate('/login', { replace: true });
    };
    window.addEventListener(SESSION_EXPIRED_EVENT, handler);
    return () => window.removeEventListener(SESSION_EXPIRED_EVENT, handler);
  }, [dispatch, navigate]);
}
