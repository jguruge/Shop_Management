import { get } from '../../lib/api'

export type ReportFilter =
  | 'from' | 'to' | 'seller' | 'customer' | 'product' | 'category' | 'supplier' | 'days' | 'alert'
  | 'saleStatus' | 'method' | 'expenseType' | 'movementType' | 'stockStatus'

export interface ReportInfo { code: string; number: string; group: string; title: string; description: string; managerOnly: boolean; filters: ReportFilter[] }
export interface ReportColumn { key: string; label: string; type: 'text' | 'money' | 'qty' | 'number' | 'percent' | 'date' | 'datetime' }
export interface ReportResult {
  code: string; number: string; title: string; subtitle: string | null; columns: ReportColumn[]
  rows: Record<string, string | number | null>[]; totals: Record<string, string | number | null> | null
  filters: { label: string; value: string }[]
}
export type ReportParams = {
  from?: string; to?: string; customerId?: number; supplierId?: number; sellerId?: number; productId?: number; alertId?: number; days?: number
  categoryId?: number; expenseTypeId?: number; saleStatus?: string; method?: string; movementType?: string; stockStatus?: string; search?: string
}

export const reportsApi = {
  list: () => get<ReportInfo[]>('/reports'),
  run: (code: string, params: ReportParams) => get<ReportResult>(`/reports/${code}`, { ...params }),
  sellers: () => get<{ id: number; name: string }[]>('/reports/sellers'),
}
