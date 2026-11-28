import { del, get, post, put, upload } from '../../lib/api'
import type { Paged } from '../../lib/types'
import type { AttributeDataType, Vehicle } from '../catalog/api'

export type ProductStatus = 'Draft' | 'Active' | 'Inactive'
export type StockStatus = 'InStock' | 'Low' | 'Out'

export interface ProductListItem {
  id: number; sku: string; name: string; brand: string | null; category: string | null; productType: string | null
  unit: string | null; stockQuantity: number; reorderLevel: number; stockStatus: StockStatus; sellingPrice: number
  minSellingPrice: number | null; garagePrice: number | null; costPrice: number | null; marginPercent: number | null
  shelfLocation: string | null; status: ProductStatus; hasPhoto: boolean; qrCode: string; sellUnits: SellUnit[]
}

export interface ProductAttribute {
  attributeId: number; name: string; code: string; dataType: AttributeDataType; unit: string | null; value: string | null
  showOnQr: boolean; showOnLabel: boolean; isActive: boolean
}
export interface PriceRange { min: number; max: number; garage: number | null; isFixed: boolean }
export interface SellUnit { id: number; label: string; factor: number; sellingPrice: number; minSellingPrice: number | null; unitCost: number | null }
export interface SellUnitInput { id?: number | null; label: string; factor: number; sellingPrice: number; minSellingPrice: number | null }

export interface ProductDetail {
  id: number; sku: string; name: string; barcode: string | null; description: string | null; status: ProductStatus
  productTypeId: number | null; productType: string | null; categoryId: number | null; category: string | null
  brandId: number | null; brand: string | null; supplierId: number | null; supplier: string | null; filter: FilterCatalogItem | null; unitId: number | null; unit: string | null; unitSymbol: string | null; unitAllowsDecimal: boolean
  purchaseUnitName: string | null; purchaseUnitFactor: number | null
  costPrice: number | null; sellingPrice: number; minSellingPrice: number | null; garagePrice: number | null; marginPercent: number | null
  priceRange: PriceRange; isTaxable: boolean
  stockQuantity: number; reorderLevel: number; reorderQuantity: number; stockStatus: StockStatus; shelfLocation: string | null
  warrantyMonths: number | null; tracksExpiry: boolean; hasVehicleCompatibility: boolean
  qrCode: string; qrUrl: string; hasPhoto: boolean
  attributes: ProductAttribute[]; partNumbers: { partNumber: string; kind: 'Oem' | 'Alternative' }[]; vehicles: Vehicle[]; sellUnits: SellUnit[]
  lastPurchase: { supplier: string; date: string; unitCost: number | null; invoiceNo: string } | null
  recentSales: { saleId: number; saleNo: string; date: string; quantity: number; unitPrice: number; customer: string | null }[]
  createdAt: string
  productCatalogItemId: number | null
}

export interface SaveProduct {
  name: string; sku?: string | null; barcode?: string | null; description?: string | null; status: ProductStatus
  productTypeId: number | null; categoryId: number | null; brandId: number | null; supplierId: number | null; filterCatalogItemId?: number | null; productCatalogItemId?: number | null; unitId: number | null
  purchaseUnitName?: string | null; purchaseUnitFactor?: number | null
  costPrice: number; sellingPrice: number; minSellingPrice: number | null; garagePrice: number | null; isTaxable: boolean
  reorderLevel: number; reorderQuantity: number; shelfLocation?: string | null; warrantyMonths?: number | null
  attributes: Record<number, string | null>; partNumbers: { partNumber: string; kind: 'Oem' | 'Alternative' }[]; vehicleIds: number[]
  openingStock?: number | null; openingReference?: string | null; sellUnits: SellUnitInput[]
  confirmTypeChange?: boolean; priceChangeReason?: string | null
}

export interface ProductQuery {
  page?: number; pageSize?: number; search?: string; categoryId?: number; productTypeId?: number; brandId?: number
  vehicleId?: number; unitIds?: number[]; stockStatus?: StockStatus; status?: ProductStatus; attributeId?: number; attributeValue?: string; sort?: string
}

export interface QrScan {
  productId: number; name: string; sku: string; qrCode: string; status: ProductStatus; hasPhoto: boolean
  sellingPrice: number; priceRange: PriceRange; costPrice: number | null; marginPercent: number | null
  stockQuantity: number; unitSymbol: string | null; stockStatus: StockStatus; shelfLocation: string | null; details: ProductDetail
}

export interface PriceHistory { field: string; oldValue: number | null; newValue: number | null; reason: string | null; changedAt: string; changedBy: string | null }
export interface ImportResult { created: number; failed: number; dryRun: boolean; rows: { row: number; name: string | null; error: string | null; productId: number | null }[] }

export const productsApi = {
  list: (q: ProductQuery) => get<Paged<ProductListItem>>('/products', { ...q }),
  get: (id: number) => get<ProductDetail>(`/products/${id}`),
  lookup: (code: string) => get<ProductDetail>('/products/lookup', { code }),
  duplicates: (name?: string, partNumber?: string, brandId?: number | null, excludeId?: number) =>
    get<{ id: number; sku: string; name: string; reason: string }[]>('/products/duplicates', { name, partNumber, brandId, excludeId }),
  save: (id: number | null, body: SaveProduct) => (id ? put<ProductDetail>(`/products/${id}`, body) : post<ProductDetail>('/products', body)),
  clone: (id: number) => post<ProductDetail>(`/products/${id}/clone`),
  setStatus: (id: number, status: ProductStatus) => post<void>(`/products/${id}/status/${status}`),
  remove: (id: number) => del(`/products/${id}`),
  priceHistory: (id: number) => get<PriceHistory[]>(`/products/${id}/price-history`),
  bulkPrice: (body: { categoryId?: number | null; brandId?: number | null; productTypeId?: number | null; percent?: number | null; amount?: number | null; applyToMinPrice: boolean; roundTo: number; reason?: string }) =>
    post<{ updated: number }>('/products/bulk-price-update', body),
  uploadPhoto: (id: number, file: File) => upload<void>(`/products/${id}/photo`, file),
  regenerateQr: (id: number) => post<ProductDetail>(`/products/${id}/qr/regenerate`),
  import: (file: File, dryRun: boolean) => upload<ImportResult>('/products/import', file, undefined, { dryRun }),
  scan: (code: string) => get<QrScan>(`/qr/${encodeURIComponent(code)}`),
}

// ---------- Filter catalogue (Sakura price list with vehicle applications) ----------

export type FilterKind = 'Oil' | 'Fuel' | 'Air' | 'Cabin' | 'Hydraulic' | 'FuelWater' | 'Other'
export const filterKindLabel: Record<FilterKind, string> = {
  Oil: 'Oil filter', Fuel: 'Fuel filter', Air: 'Air filter', Cabin: 'Aircon filter', Hydraulic: 'Hydraulic filter', FuelWater: 'Fuel water separator', Other: 'Other',
}
export interface FilterProduct { id: number; name: string; sku: string; stock: number; unit: string | null; sellingPrice: number; status: string }
export interface FilterCatalogItem {
  id: number; brand: string; kind: FilterKind; partNo: string; makerNo: string | null; crossReference: string | null
  makeGroup: string; applications: string; listPrice: number | null; source: string; products: FilterProduct[]
}

export const filterCatalogApi = {
  search: (q: { search?: string; kind?: FilterKind; make?: string; page?: number; pageSize?: number }) => get<Paged<FilterCatalogItem>>('/filter-catalog', { ...q }),
  get: (id: number) => get<FilterCatalogItem>(`/filter-catalog/${id}`),
  makes: (kind?: FilterKind) => get<{ make: string; count: number }[]>('/filter-catalog/makes', { kind }),
}

// "Hiace, Coaster, Hilux" → ["Hiace", "Coaster", "Hilux"]; brackets like "(2E)" stay with their vehicle
// SC- numbers are the distributor's; the shop goes by Sakura's own C- number for those filters (SC-1706 = C-1706).
// The SC- number stays in the data (price lists are matched by it) but is not shown.
export function filterCodes(f: { partNo: string; makerNo: string | null }): { main: string; alt: string | null } {
  const same = !!f.makerNo && f.makerNo.toUpperCase() === f.partNo.toUpperCase()
  if (/^SC-/i.test(f.partNo) && f.makerNo && !same) return { main: f.makerNo, alt: null }
  return { main: f.partNo, alt: same ? null : f.makerNo }
}

export function splitApplications(text: string): string[] {
  const out: string[] = []
  let depth = 0, current = ''
  for (const ch of text) {
    if (ch === '(') depth++
    if (ch === ')') depth = Math.max(0, depth - 1)
    if (ch === ',' && depth === 0) { if (current.trim()) out.push(current.trim()); current = '' } else current += ch
  }
  if (current.trim()) out.push(current.trim())
  // "NP70, 80, Tercel" → "NP70, 80" stays one vehicle
  return out.reduce<string[]>((list, part) => {
    if (list.length && /^[\d(]/.test(part)) list[list.length - 1] += `, ${part}`
    else list.push(part)
    return list
  }, [])
}

// ---------- Price list updates (upload a newer filter price list PDF) ----------

export type PriceListImportStatus = 'Reading' | 'Ready' | 'Applied' | 'Failed' | 'Discarded'
export interface PriceListImport {
  id: number; brand: string; fileName: string; status: PriceListImportStatus; reader: string | null; edition: string | null
  error: string | null; rowCount: number; createdAt: string; uploadedBy: string | null; appliedAt: string | null; appliedSummary: string | null
}
export type PriceListChange = 'PriceUp' | 'PriceDown' | 'Same' | 'DetailsChanged' | 'New' | 'Missing'
export interface PriceListReviewRow {
  change: PriceListChange; kind: FilterKind; make: string; partNo: string; makerNo: string | null; applications: string
  oldPrice: number | null; newPrice: number | null; changePercent: number | null; oldApplications: string | null; catalogId: number | null
  products: { id: number; name: string; sellingPrice: number; minSellingPrice: number | null }[]
}
export interface PriceListReview {
  import: PriceListImport
  summary: { rows: number; priceUp: number; priceDown: number; same: number; detailsChanged: number; new: number; missing: number; productsAffected: number }
  rows: PriceListReviewRow[]
}
export type ProductPriceMode = 'Keep' | 'ListPrice' | 'SameChange'
export type PriceListReader = 'auto' | 'agent' | 'builtin'

export const priceListApi = {
  reader: () => get<{ agentAvailable: boolean; builtInReader: string }>('/filter-catalog/imports/reader'),
  list: () => get<PriceListImport[]>('/filter-catalog/imports'),
  upload: (file: File, brand: string, reader: PriceListReader) => upload<PriceListImport>('/filter-catalog/imports', file, undefined, { brand, reader }),
  review: (id: number) => get<PriceListReview>(`/filter-catalog/imports/${id}`),
  apply: (id: number, body: { productPrices: ProductPriceMode; updateMinPrice: boolean; addNewFilters: boolean }) =>
    post<PriceListImport>(`/filter-catalog/imports/${id}/apply`, body),
  retry: (id: number) => post<void>(`/filter-catalog/imports/${id}/retry`),
  discard: (id: number) => post<void>(`/filter-catalog/imports/${id}/discard`),
}

// What our selling price becomes for each option (same rounding as the server)
export function newSellingPrice(mode: ProductPriceMode, selling: number, oldList: number | null, newList: number | null): number | null {
  if (mode === 'Keep' || newList == null || oldList === newList) return null
  if (mode === 'ListPrice') return newList
  return oldList && oldList > 0 ? Math.round((selling * newList) / oldList) : null
}
