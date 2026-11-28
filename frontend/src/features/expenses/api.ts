import { del, get, post, put, upload } from '../../lib/api'
import type { Paged, PaymentMethod } from '../../lib/types'

export interface ExpenseType { id: number; name: string; isActive: boolean }
export interface Expense {
  id: number; expenseDate: string; expenseTypeId: number; expenseType: string; amount: number; method: PaymentMethod
  paidTo: string | null; note: string | null; hasReceipt: boolean; createdBy: string | null; createdAt: string
}
export interface SaveExpense { expenseDate?: string | null; expenseTypeId: number; amount: number; method: PaymentMethod; paidTo?: string | null; note?: string | null }
export interface CashSession {
  id: number; userId: number; userName: string; openedAt: string; openingCash: number; closedAt: string | null; cashSales: number
  cashCollections: number; cashExpenses: number; cashIn: number; cashOut: number; expectedCash: number; countedCash: number | null
  difference: number | null; notes: string | null; movements: { id: number; type: 'In' | 'Out'; amount: number; reason: string; createdAt: string }[]
}

export const expensesApi = {
  types: () => get<ExpenseType[]>('/expense-types'),
  saveType: (id: number | null, body: { name: string; isActive: boolean }) => (id ? put<ExpenseType>(`/expense-types/${id}`, body) : post<ExpenseType>('/expense-types', body)),
  list: (q: { from?: string; to?: string; expenseTypeId?: number; search?: string; page?: number; pageSize?: number }) => get<Paged<Expense>>('/expenses', { ...q }),
  save: (id: number | null, body: SaveExpense) => (id ? put<Expense>(`/expenses/${id}`, body) : post<Expense>('/expenses', body)),
  remove: (id: number) => del(`/expenses/${id}`),
  deleteType: (id: number) => del(`/expense-types/${id}`),
  uploadReceipt: (id: number, file: File) => upload<void>(`/expenses/${id}/receipt`, file),

  current: () => get<CashSession | undefined>('/cash-sessions/current').then((s) => s ?? null),
  sessions: (from?: string, to?: string) => get<CashSession[]>('/cash-sessions', { from, to }),
  open: (openingCash: number, notes?: string) => post<CashSession>('/cash-sessions/open', { openingCash, notes }),
  movement: (id: number, body: { type: 'In' | 'Out'; amount: number; reason: string }) => post<CashSession>(`/cash-sessions/${id}/movements`, body),
  close: (id: number, body: { countedCash: number; notes?: string; denominations?: Record<number, number> }) => post<CashSession>(`/cash-sessions/${id}/close`, body),
}
