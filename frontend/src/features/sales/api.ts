import { get, post } from '../../lib/api'
import type { Paged, PaymentMethod } from '../../lib/types'

export type SaleStatus = 'Completed' | 'Voided' | 'PartiallyReturned' | 'Returned'
export interface SaleItemInput { productId: number | null; quantity: number; unitPrice?: number | null; discount: number; sellUnitId?: number | null; manualName?: string; manualUnit?: string }
export interface PaymentInput { method: PaymentMethod; amount: number; reference?: string | null; chequeNo?: string | null; chequeDate?: string | null }
export interface CreateSale {
  customerId?: number | null; vehicleNo?: string | null; items: SaleItemInput[]; billDiscount: number; payments: PaymentInput[]
  notes?: string | null; approvalPin?: string | null; freeOfCharge?: boolean
}
export interface SaleListItem {
  id: number; saleNo: string; saleDate: string; customerName: string | null; customerId: number | null; seller: string; total: number
  paidAmount: number; balanceAmount: number; returnedAmount: number; status: SaleStatus; itemCount: number; paymentMethods: string; isFreeOfCharge: boolean
}
export interface SaleItem {
  id: number; productId: number | null; productName: string; sku: string; unitSymbol: string | null; unitLabel: string | null; quantity: number; unitPrice: number
  discount: number; lineTotal: number; returnedQuantity: number; unitCost: number | null; approvedBy: string | null
}
export interface SaleDetail {
  id: number; saleNo: string; saleDate: string; customerId: number | null; customerName: string | null; customerMobile: string | null
  sellerId: number; seller: string; vehicleNo: string | null; subtotal: number; discount: number; total: number; paidAmount: number
  balanceAmount: number; returnedAmount: number; status: SaleStatus; notes: string | null; voidReason: string | null; dueDate: string | null
  isFreeOfCharge: boolean; approvedBy: string | null
  customerOutstanding: number | null; grossProfit: number | null; items: SaleItem[]
  payments: { method: PaymentMethod; amount: number; reference: string | null; chequeNo: string | null; chequeDate: string | null }[]
}

export const salesApi = {
  list: (q: { from?: string; to?: string; customerId?: number; sellerId?: number; status?: SaleStatus; credit?: boolean; search?: string; page?: number; pageSize?: number }) =>
    get<Paged<SaleListItem>>('/sales', { ...q }),
  get: (id: number) => get<SaleDetail>(`/sales/${id}`),
  create: (body: CreateSale) => post<SaleDetail>('/sales', body),
  void: (id: number, reason: string) => post<SaleDetail>(`/sales/${id}/void`, { reason }),
  return: (id: number, items: { saleItemId: number; quantity: number; restock: boolean }[], reason?: string) =>
    post<{ returnNo: string; amount: number; creditedToAccount: number; cashRefund: number; sale: SaleDetail }>(`/sales/${id}/returns`, { items, reason }),
}
