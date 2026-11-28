import { get } from '../../lib/api'

export interface Kpi { key: string; label: string; value: number; previous: number | null; format: 'money' | 'percent' | 'number' }
export interface SeriesPoint { date: string; group: string; value: number }
export interface NamedValue { name: string; value: number; secondary: number | null; tertiary: number | null }

export interface BusinessDashboard {
  kpis: Kpi[]; salesTrend: SeriesPoint[]; paymentMix: SeriesPoint[]; cashVsCredit: NamedValue[]; salesByCategory: NamedValue[]
  topProducts: { productId: number; name: string; quantity: number; revenue: number; profit: number | null }[]
  slowStock: { productId: number; name: string; stock: number; value: number; lastSold: string | null }[]
  lubricantLitres: NamedValue[]; profitByBrand: NamedValue[]; stockValueByCategory: NamedValue[]; purchasesBySupplier: NamedValue[]
  payablesAging: NamedValue[]; cashFlow: SeriesPoint[]; expensesByType: NamedValue[]
  sellers: { userId: number; name: string; bills: number; sales: number; averageBill: number; discounts: number; belowMinApprovals: number; creditGiven: number }[]
  discounts: SeriesPoint[]
}
export interface Debtor { customerId: number; name: string; mobile: string; outstanding: number; overdue: number; daysOverdue: number; lastPayment: string | null }
export interface CustomerDashboard {
  kpis: Kpi[]; aging: NamedValue[]; topDebtors: Debtor[]; collectionsTrend: SeriesPoint[]; weeklyAlertHistory: SeriesPoint[]
  topCustomers: { customerId: number; name: string; revenue: number; profit: number | null; visits: number }[]
  customerMix: NamedValue[]; newVsReturning: SeriesPoint[]; averageDaysToPay: NamedValue[]
  creditUtilisation: { customerId: number; name: string; outstanding: number; creditLimit: number; percent: number }[]
  vehiclesServed: NamedValue[]
  promisesDue: { customerId: number; name: string; mobile: string; promiseDate: string; outstanding: number; note: string | null }[]
}
export interface SellerDashboard { kpis: Kpi[]; mySalesTrend: SeriesPoint[]; myOverdueCustomers: Debtor[]; lowStock: NamedValue[] }

export type ProfitPeriodKind = 'day' | 'week' | 'month'
export interface ProfitPeriod { start: string; bills: number; revenue: number; cost: number; profit: number; marginPercent: number | null }
export interface ProductProfit {
  productId: number; name: string; sku: string; category: string; unit: string | null; quantity: number
  revenue: number; cost: number; profit: number; marginPercent: number | null
}
export interface ProfitDashboard {
  period: ProfitPeriodKind; kpis: Kpi[]; quick: Kpi[]; periods: ProfitPeriod[]; products: ProductProfit[]; byCategory: NamedValue[]
  productName: string | null; categoryName: string | null
}
export interface ProfitQuery { from: string; to: string; period?: ProfitPeriodKind; productId?: number; categoryId?: number }

export const dashboardApi = {
  profit: (q: ProfitQuery) => get<ProfitDashboard>('/dashboard/profit', { ...q }),
  business: (from: string, to: string) => get<BusinessDashboard>('/dashboard/business', { from, to }),
  customers: (from: string, to: string) => get<CustomerDashboard>('/dashboard/customers', { from, to }),
  me: () => get<SellerDashboard>('/dashboard/me'),
}
