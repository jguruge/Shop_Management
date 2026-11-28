import { get, post, put } from '../../lib/api'
import type { Paged } from '../../lib/types'
import type { CustomerType } from '../customers/api'

export interface CreditSale {
  id: number; saleId: number; saleNo: string; saleDate: string; customerId: number; customerName: string; mobile: string
  creditAmount: number; paidAmount: number; returnCredit: number; writtenOffAmount: number; balance: number; dueDate: string
  status: string; daysOverdue: number; promiseToPayDate: string | null; seller: string; items: string
}
export interface AgingRow { customerId: number; name: string; mobile: string; current: number; days1To7: number; days8To30: number; days31To60: number; days61To90: number; over90: number; total: number }
export interface CollectionItem {
  customerId: number; name: string; mobile: string; type: CustomerType; outstanding: number; overdue: number; oldestUnpaidDate: string
  daysOverdue: number; lastPaymentDate: string | null; promiseDate: string | null; lastNote: string | null; unpaidInvoices: number
}
export interface WeeklyAlertSummary { id: number; weekEnding: string; customerCount: number; totalOutstanding: number; totalOverdue: number; generatedAt: string }
export interface WeeklyAlertLine {
  customerId: number; customerName: string; mobile: string; outstanding: number; overdue: number; oldestUnpaidDate: string
  daysSinceOldest: number; lastPaymentDate: string | null; currentOutstanding: number; products: string[]
}
export interface WeeklyAlert extends WeeklyAlertSummary { lines: WeeklyAlertLine[] }

export const receivablesApi = {
  credits: (q: { customerId?: number; status?: string; sellerId?: number; search?: string; page?: number; pageSize?: number }) =>
    get<Paged<CreditSale>>('/receivables', { ...q }),
  aging: (mine = false) => get<{ rows: AgingRow[]; totals: AgingRow }>('/receivables/aging', { mine }),
  collectionList: (overdueOnly = false, mine = false) => get<CollectionItem[]>('/receivables/collection-list', { overdueOnly, mine }),
  writeOff: (id: number, reason: string) => post<void>(`/receivables/${id}/write-off`, { reason }),
  promise: (id: number, promiseToPayDate: string | null) => put<void>(`/receivables/${id}/promise`, { promiseToPayDate }),

  weeklyAlerts: () => get<WeeklyAlertSummary[]>('/weekly-alerts'),
  latestAlert: () => get<WeeklyAlert | undefined>('/weekly-alerts/latest').then((a) => a ?? null),
  alert: (id: number) => get<WeeklyAlert>(`/weekly-alerts/${id}`),
  runAlert: () => post<WeeklyAlert>('/weekly-alerts/run'),
  sendReminders: (id: number, language: string) => post<{ sent: number; failed: number }>(`/weekly-alerts/${id}/send-reminders`, undefined, { language }),
}
