import { del, get, post, put } from '../../lib/api'
import type { Paged, PaymentMethod } from '../../lib/types'

export type CustomerType = 'WalkIn' | 'Regular' | 'Garage' | 'Fleet' | 'ThreeWheeler'
export const customerTypes: CustomerType[] = ['WalkIn', 'Regular', 'Garage', 'Fleet', 'ThreeWheeler']
export const customerTypeLabel: Record<CustomerType, string> = {
  WalkIn: 'Walk-in', Regular: 'Regular', Garage: 'Garage / Mechanic', Fleet: 'Fleet / Company', ThreeWheeler: 'Three-wheeler driver',
}

export interface CustomerListItem {
  id: number; code: string; name: string; type: CustomerType; mobile: string; city: string | null; creditAllowed: boolean
  creditLimit: number; outstanding: number; overdue: number; status: 'Active' | 'Blocked'; vehicles: string[]
}
export interface CustomerVehicle { id?: number | null; vehicleNo: string; make?: string | null; model?: string | null; year?: number | null }
export interface Account {
  totalPurchases: number; totalPaid: number; outstanding: number; overdue: number; advance: number; creditLimit: number
  availableCredit: number; oldestUnpaidDate: string | null; overdueDays: number; lastPaymentDate: string | null; unpaidInvoices: number
}
export interface CustomerDetail {
  id: number; code: string; name: string; type: CustomerType; mobile: string; phone2: string | null; nicOrBrn: string | null
  address: string | null; city: string | null; email: string | null; creditAllowed: boolean; creditLimit: number; creditPeriodDays: number
  priceLevel: 'Retail' | 'Garage'; guarantorName: string | null; guarantorPhone: string | null; notes: string | null
  status: 'Active' | 'Blocked'; vehicles: CustomerVehicle[]; account: Account; createdAt: string
}
export interface SaveCustomer {
  name: string; type: CustomerType; mobile: string; phone2?: string | null; nicOrBrn?: string | null; address?: string | null
  city?: string | null; email?: string | null; creditAllowed: boolean; creditLimit: number; creditPeriodDays?: number | null
  priceLevel: 'Retail' | 'Garage'; guarantorName?: string | null; guarantorPhone?: string | null; notes?: string | null
  status: 'Active' | 'Blocked'; vehicles: CustomerVehicle[]
}
export interface CreditCheck {
  creditAllowed: boolean; creditLimit: number; outstanding: number; overdue: number; maxDaysOverdue: number; advance: number
  availableCredit: number; blocked: boolean; blockReason: string | null
}
export interface Payment {
  id: number; receiptNo: string; customerId: number; customerName: string; paymentDate: string; amount: number; unallocatedAmount: number
  method: PaymentMethod; reference: string | null; chequeNo: string | null; chequeDate: string | null; status: 'Active' | 'Reversed'
  reverseReason: string | null; receivedBy: string | null; allocations: { creditSaleId: number; saleNo: string; amount: number }[]; balanceAfter: number
}
export interface StatementLine { date: string; type: string; reference: string; description: string | null; debit: number; credit: number; balance: number }
export interface Statement { customerId: number; customerName: string; mobile: string; from: string; to: string; openingBalance: number; lines: StatementLine[]; closingBalance: number }
export interface PurchaseHistory { saleId: number; saleNo: string; date: string; vehicleNo: string | null; total: number; balance: number; status: string; items: string }
export interface Note { id: number; note: string; promiseDate: string | null; createdAt: string; createdBy: string | null }
export interface Reminder { id: number; channel: 'Sms' | 'WhatsApp' | 'Email'; message: string; status: string; sentAt: string; sentBy: string | null }

export const customersApi = {
  remove: (id: number) => del(`/customers/${id}`),
  list: (q: { search?: string; type?: CustomerType; status?: string; withBalance?: boolean; overdue?: boolean; page?: number; pageSize?: number }) =>
    get<Paged<CustomerListItem>>('/customers', { ...q }),
  get: (id: number) => get<CustomerDetail>(`/customers/${id}`),
  save: (id: number | null, body: SaveCustomer) => (id ? put<CustomerDetail>(`/customers/${id}`, body) : post<CustomerDetail>('/customers', body)),
  creditCheck: (id: number, amount = 0) => get<CreditCheck>(`/customers/${id}/credit-check`, { amount }),
  purchases: (id: number) => get<PurchaseHistory[]>(`/customers/${id}/purchases`),
  payments: (id: number) => get<Payment[]>(`/customers/${id}/payments`),
  pay: (id: number, body: { amount: number; method: PaymentMethod; reference?: string; chequeNo?: string; chequeDate?: string; allocations?: { creditSaleId: number; amount: number }[] }) =>
    post<Payment>(`/customers/${id}/payments`, body),
  reversePayment: (paymentId: number, reason: string) => post<Payment>(`/customer-payments/${paymentId}/reverse`, { reason }),
  statement: (id: number, from: string, to: string) => get<Statement>(`/customers/${id}/statement`, { from, to }),
  notes: (id: number) => get<Note[]>(`/customers/${id}/notes`),
  addNote: (id: number, note: string, promiseDate?: string | null) => post<Note>(`/customers/${id}/notes`, { note, promiseDate }),
  reminders: (id: number) => get<Reminder[]>(`/customers/${id}/reminders`),
  reminderText: (id: number, language: string) => get<{ message: string }>(`/customers/${id}/reminder-text`, { language }),
  sendReminder: (id: number, body: { channel: 'Sms' | 'WhatsApp' | 'Email'; language?: string; message?: string }) => post<Reminder>(`/customers/${id}/reminders`, body),
}
