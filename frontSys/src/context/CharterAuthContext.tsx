import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import * as charter from '../api/charter';
import type { CharterRole, CharterUser, RegisterBody } from '../api/charter';

interface CharterAuthValue {
  user: CharterUser | null;
  hasRole: (role: CharterRole) => boolean;
  login: (email: string, password: string) => Promise<CharterUser>;
  register: (body: RegisterBody) => Promise<CharterUser>;
  logout: () => void;
}

const Ctx = createContext<CharterAuthValue | null>(null);

export function CharterAuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<CharterUser | null>(() => charter.getSession()?.user ?? null);

  useEffect(() => charter.onSessionChange(() => { setUser(charter.getSession()?.user ?? null); }), []);

  const hasRole = useCallback((role: CharterRole) => !!user?.roles.includes(role), [user]);

  const value = useMemo<CharterAuthValue>(
    () => ({ user, hasRole, login: charter.login, register: charter.register, logout: charter.logout }),
    [user, hasRole],
  );

  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}

export function useCharterAuth(): CharterAuthValue {
  const ctx = useContext(Ctx);
  if (!ctx) throw new Error('useCharterAuth must be used within CharterAuthProvider');
  return ctx;
}
