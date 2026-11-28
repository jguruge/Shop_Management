import { get, post } from '../../lib/api'
import type { Paged } from '../../lib/types'

export type MovementType = 'OpeningBalance' | 'Purchase' | 'Sale' | 'SalesReturn' | 'PurchaseReturn' | 'Adjustment' | 'SaleVoid'
export type AdjustmentReason = 'CountCorrection' | 'Damaged' | 'Expired' | 'Lost' | 'Found' | 'InternalUse'
export const adjustmentReasons: AdjustmentReason[] = ['CountCorrection', 'Damaged', 'Expired', 'Lost', 'Found', 'InternalUse']

export interface Movement {
  id: number; productId: number; productName: string; sku: string; type: MovementType; quantity: number; unitCost: number | null
  balanceAfter: number; reason: AdjustmentReason | null; referenceType: string | null; referenceId: number | null
  referenceNo: string | null; note: string | null; occurredAt: string; createdBy: string | null
}
export interface ReorderSuggestion {
  productId: number; sku: string; name: string; brand: string | null; stock: number; reorderLevel: number; suggestedQty: number
  lastSupplier: string | null; lastCost: number | null; lastPurchaseDate: string | null
}

export const inventoryApi = {
  movements: (q: { productId?: number; type?: MovementType; from?: string; to?: string; search?: string; page?: number; pageSize?: number }) =>
    get<Paged<Movement>>('/inventory/movements', { ...q }),
  adjust: (body: { productId: number; quantity: number; reason: AdjustmentReason; note?: string }) => post<Movement>('/inventory/adjustments', body),
  reorder: () => get<ReorderSuggestion[]>('/inventory/reorder-suggestions'),
}
