import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { UNAUTHORIZED_EVENT } from '../lib/api'
import { queryClient } from '../lib/queryClient'
import { tokens } from '../lib/tokens'
import { authApi, type User } from './api'
import { AuthContext } from './context'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null)
  const [initializing, setInitializing] = useState(() => tokens.access() !== null)

  const logout = useCallback(() => {
    const refresh = tokens.refresh()
    if (refresh) authApi.logout(refresh).catch(() => undefined)
    tokens.clear()
    queryClient.clear()
    setUser(null)
  }, [])

  const login = useCallback(async (usernameOrEmail: string, password: string) => {
    const response = await authApi.login(usernameOrEmail, password)
    tokens.set(response.accessToken, response.refreshToken)
    setUser(response.user)
    return response.user
  }, [])

  const refreshUser = useCallback(async () => setUser(await authApi.me()), [])

  useEffect(() => {
    if (!tokens.access()) return
    authApi.me().then(setUser).catch(logout).finally(() => setInitializing(false))
  }, [logout])

  useEffect(() => {
    const handler = () => setUser(null)
    window.addEventListener(UNAUTHORIZED_EVENT, handler)
    return () => window.removeEventListener(UNAUTHORIZED_EVENT, handler)
  }, [])

  const value = useMemo(
    () => ({
      user, initializing, login, logout, refreshUser,
      isManager: user?.role === 'Admin' || user?.role === 'Manager',
      isAdmin: user?.role === 'Admin',
    }),
    [user, initializing, login, logout, refreshUser],
  )
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
