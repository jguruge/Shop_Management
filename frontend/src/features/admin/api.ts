import { del, get, post, put } from '../../lib/api'
import type { Paged, Role } from '../../lib/types'

export interface UserItem { id: number; username: string; fullName: string; email: string; mobile: string | null; role: Role; isActive: boolean; lastLoginAt: string | null; isLocked: boolean }

export interface AppSettings {
  shop: { name: string; address: string | null; phone: string | null; email: string | null; vatNo: string | null; receiptFooter: string }
  sales: { allowNegativeStock: boolean; maxSellerDiscountPercent: number; pettyCashLimit: number }
  credit: { defaultCreditPeriodDays: number; blockWhenOverLimit: boolean; blockWhenOverdueDays: number }
  weeklyAlert: { day: string; hour: number; minute: number; includeNotDueOlderThanDays: number }
  stock: { costingMethod: 'LastCost' | 'WeightedAverage' }
  qr: { baseUrl: string; showPriceOnLabel: boolean; publicPage: boolean; defaultLabelSize: string }
  numbering: { salePrefix: string; receiptPrefix: string; returnPrefix: string; customerPrefix: string }
  templates: { paymentReminderEn: string; paymentReminderSi: string }
}

export interface AuditEntry { id: number; userId: number | null; username: string | null; action: string; entityType: string; entityId: string | null; changesJson: string | null; occurredAt: string }

export const adminApi = {
  deleteUser: (id: number) => del(`/users/${id}`),
  users: () => get<UserItem[]>('/users'),
  createUser: (body: { username: string; fullName: string; email: string; mobile?: string; role: string; password: string }) => post<UserItem>('/users', body),
  updateUser: (id: number, body: { fullName: string; email: string; mobile?: string | null; role: string; isActive: boolean }) => put<UserItem>(`/users/${id}`, body),
  resetPassword: (id: number, newPassword: string) => post<void>(`/users/${id}/reset-password`, { newPassword }),
  settings: () => get<AppSettings>('/settings'),
  saveSettings: (body: AppSettings) => put<AppSettings>('/settings', body),
  audit: (q: { search?: string; entityType?: string; page?: number; pageSize?: number }) => get<Paged<AuditEntry>>('/audit-log', { ...q }),
}
