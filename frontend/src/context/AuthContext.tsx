import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { authApi, getStoredToken, isPersistentSession, setStoredToken } from '../api';
import type { UserInfoDto, UserRole } from '../types';

const INACTIVITY_TIMEOUT_MS = 30 * 60 * 1000; // 30 minutos de inactividad

interface AuthContextValue {
  user: UserInfoDto | null;
  loading: boolean;
  isAuthenticated: boolean;
  hasRole: (...roles: UserRole[]) => boolean;
  login: (username: string, password: string, remember?: boolean) => Promise<UserInfoDto>;
  logout: () => void;
  updateSession: (token: string, updatedUser: UserInfoDto) => void;
  refreshUser: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<UserInfoDto | null>(null);
  const [loading, setLoading] = useState<boolean>(() => Boolean(getStoredToken()));
  const inactivityTimerRef = useRef<number | null>(null);

  const refreshUser = useCallback(async () => {
    const token = getStoredToken();
    if (!token) {
      setUser(null);
      setLoading(false);
      return;
    }
    try {
      const me = await authApi.me();
      setUser(me);
    } catch {
      setStoredToken(null);
      setUser(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    refreshUser();
  }, [refreshUser]);

  const login = useCallback(async (username: string, password: string, remember = false) => {
    const res = await authApi.login(username, password);
    setStoredToken(res.token, remember);
    setUser(res.user);
    return res.user;
  }, []);

  const logout = useCallback(() => {
    if (getStoredToken()) {
      authApi.logout().catch(() => {
        // Ignorar errores de red al cerrar sesión
      });
    }
    setStoredToken(null);
    setUser(null);
  }, []);

  const updateSession = useCallback((token: string, updatedUser: UserInfoDto) => {
    setStoredToken(token, isPersistentSession());
    setUser(updatedUser);
  }, []);

  // Cierre automático por inactividad en equipos institucionales
  useEffect(() => {
    if (!user) {
      if (inactivityTimerRef.current !== null) {
        window.clearTimeout(inactivityTimerRef.current);
        inactivityTimerRef.current = null;
      }
      return;
    }

    const resetTimer = () => {
      if (inactivityTimerRef.current !== null) {
        window.clearTimeout(inactivityTimerRef.current);
      }
      inactivityTimerRef.current = window.setTimeout(() => {
        logout();
        if (window.location.pathname.startsWith('/admin')) {
          window.location.assign('/login?reason=inactivity');
        }
      }, INACTIVITY_TIMEOUT_MS);
    };

    resetTimer();
    const events: Array<keyof WindowEventMap> = ['mousemove', 'keydown', 'click', 'scroll'];
    for (const ev of events) {
      window.addEventListener(ev, resetTimer, { passive: true });
    }

    return () => {
      if (inactivityTimerRef.current !== null) {
        window.clearTimeout(inactivityTimerRef.current);
        inactivityTimerRef.current = null;
      }
      for (const ev of events) {
        window.removeEventListener(ev, resetTimer);
      }
    };
  }, [user, logout]);

  const hasRole = useCallback(
    (...roles: UserRole[]) => Boolean(user && roles.includes(user.rol)),
    [user]
  );

  return (
    <AuthContext.Provider
      value={{
        user,
        loading,
        isAuthenticated: Boolean(user),
        hasRole,
        login,
        logout,
        updateSession,
        refreshUser,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error('useAuth debe utilizarse dentro de AuthProvider.');
  }
  return ctx;
}
