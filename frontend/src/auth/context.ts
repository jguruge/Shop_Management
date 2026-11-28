import { createContext, useContext } from 'react'
import type { User } from './api'

export interface AuthValue {
  user: User | null
  initializing: boolean
  login: (usernameOrEmail: string, password: string) => Promise<User>
  logout: () => void
  refreshUser: () => Promise<void>
  isManager: boolean
  isAdmin: boolean
}

export const AuthContext = createContext<AuthValue | null>(null)

export function useAuth() {
  const value = useContext(AuthContext)
  if (!value) throw new Error('useAuth must be used inside AuthProvider')
  return value
}
