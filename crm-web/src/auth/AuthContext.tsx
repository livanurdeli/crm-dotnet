import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react'
import { api, hasStoredSession, jsonBody, onAuthChange, refreshSession, setSession, storedRefreshToken } from '../api/client'
import type { AuthResponse, User } from '../api/types'

interface AuthState {
  user: User | null
  loading: boolean // Açılışta kayıtlı oturum yenileniyor
  login: (email: string, password: string) => Promise<void>
  logout: () => Promise<void>
}

const AuthContext = createContext<AuthState | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null)
  const [loading, setLoading] = useState(hasStoredSession())

  useEffect(() => {
    // Oturum her değiştiğinde (giriş, yenileme, refresh başarısız → çıkış) kullanıcıyı güncelle
    const off = onAuthChange((auth) => setUser(auth?.user ?? null))
    if (hasStoredSession()) refreshSession().finally(() => setLoading(false))
    return off
  }, [])

  const login = useCallback(async (email: string, password: string) => {
    setSession(await api<AuthResponse>('/api/auth/login', jsonBody('POST', { email, password })))
  }, [])

  const logout = useCallback(async () => {
    const refreshToken = storedRefreshToken()
    try {
      // Sunucuda da iptal et: çalınmış bir refresh token çıkıştan sonra kullanılamasın
      if (refreshToken) await api('/api/auth/logout', jsonBody('POST', { refreshToken }))
    } finally {
      setSession(null)
    }
  }, [])

  return <AuthContext.Provider value={{ user, loading, login, logout }}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthState {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth, AuthProvider içinde kullanılmalı')
  return ctx
}
