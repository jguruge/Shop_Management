import { get, post } from '../lib/api'
import type { Role } from '../lib/types'

export interface User {
  id: number
  username: string
  email: string
  fullName: string
  role: Role
  mustChangePassword: boolean
  hasApprovalPin: boolean
}

export interface LoginResponse {
  accessToken: string
  expiresAt: string
  refreshToken: string
  user: User
}

export const authApi = {
  login: (usernameOrEmail: string, password: string) => post<LoginResponse>('/auth/login', { usernameOrEmail, password }),
  me: () => get<User>('/auth/me'),
  logout: (refreshToken: string) => post<void>('/auth/logout', { refreshToken }),
  changePassword: (currentPassword: string, newPassword: string) => post<void>('/auth/change-password', { currentPassword, newPassword }),
  setPin: (password: string, pin: string) => post<void>('/auth/approval-pin', { password, pin }),
  verifyPin: (pin: string) => post<{ approverId: number; approverName: string }>('/approvals/verify-pin', { pin }),
}
