import { del, get, post, put, upload } from '../../lib/api'
import type { Paged, PaymentMethod } from '../../lib/types'

export interface Supplier {
  id: number; name: string; contactPerson: string | null; phone: string | null; phone2: string | null; email: string | null
  address: string | null; vatNo: string | null; paymentTermsDays: number; bankDetails: string | null; ourCustomerCode: string | null
  invoiceDateFormat: string; chequePayeeName: string | null; notes: string | null; isActive: boolean
  totalPurchased: number; balance: number; lastPurchaseDate: string | null
}
export type SaveSupplier = Omit<Supplier, 'id' | 'totalPurchased' | 'balance' | 'lastPurchaseDate'>

export type InvoiceStatus = 'Draft' | 'Posted' | 'Cancelled'
export type PaymentType = 'Credit' | 'Cash'
export type OcrStatus = 'Pending' | 'Processing' | 'Done' | 'Failed'

export interface InvoiceListItem {
  id: number; supplierName: string; supplierId: number; supplierInvoiceNo: string; invoiceDate: string; dueDate: string | null
  grandTotal: number; paidAmount: number; balance: number; status: InvoiceStatus; source: 'Manual' | 'Ocr'; paymentType: PaymentType; lineCount: number
}

export interface LineInput {
  productId: number | null; supplierItemCode?: string | null; supplierDescription?: string | null; packQty: number
  packUnitCode?: string | null; litres?: number | null; unitFactor?: number | null; ratePerPack: number; discount: number
  printedLineTotal?: number | null
}

export interface SaveInvoice {
  supplierId: number; supplierInvoiceNo: string; invoiceDate: string; supplyDate?: string | null; dueDate?: string | null
  supplierOrderNo?: string | null; placeOfSupply?: string | null; deliveryMode?: string | null; paymentType: PaymentType
  discount: number; tax: number; otherCharges: number; printedGrandTotal?: number | null; notes?: string | null
  source: 'Manual' | 'Ocr'; documentIds: number[]; lines: LineInput[]
}

export interface InvoiceLine {
  id: number; lineNo: number; productId: number | null; productName: string | null; productSku: string | null; unitSymbol: string | null
  supplierItemCode: string | null; supplierDescription: string | null; packQty: number; packUnitCode: string | null; litres: number | null
  unitFactor: number; stockQty: number; ratePerPack: number; discount: number; lineTotal: number; unitCost: number
}

export interface InvoiceDetail {
  id: number; supplierId: number; supplierName: string; supplierInvoiceNo: string; invoiceDate: string; supplyDate: string | null
  dueDate: string | null; supplierOrderNo: string | null; placeOfSupply: string | null; deliveryMode: string | null; paymentType: PaymentType
  subtotal: number; totalLitres: number | null; discount: number; tax: number; otherCharges: number; grandTotal: number
  printedGrandTotal: number | null; paidAmount: number; balance: number; status: InvoiceStatus; source: 'Manual' | 'Ocr'
  postedAt: string | null; notes: string | null; lines: InvoiceLine[]
  documents: { id: number; fileName: string; contentType: string; ocrStatus: OcrStatus; ocrError: string | null; createdAt: string }[]
  warnings: string[]
}

export interface PriceReviewItem { productId: number; name: string; newCost: number; sellingPrice: number; minSellingPrice: number | null; issue: string }

export type FieldState = 'Ok' | 'Check' | 'Missing'
export interface ReviewLine {
  itemNo: number | null; supplierItemCode: string | null; description: string | null; packQty: number | null; packUnitCode: string | null
  packUnitName: string; litres: number | null; ratePerPack: number | null; discount: number | null; printedLineTotal: number | null
  productId: number | null; matchedBy: string | null; unitFactor: number | null
  suggestions: { productId: number; name: string; sku: string; unitSymbol: string | null; score: number }[]
  state: FieldState; note: string | null
}
export interface OcrReview {
  documentId: number; status: OcrStatus; error: string | null; provider: string | null; durationMs: number | null; purchaseInvoiceId: number | null
  supplier: { supplierId: number | null; name: string | null; phone: string | null; email: string | null; vatNo: string | null; address: string | null; matchedBy: string | null; dateFormat: string } | null
  invoiceNo: string | null; invoiceDate: string | null; supplyDate: string | null; dueDate: string | null
  orderNo: string | null; ourCustomerCode: string | null; purchaserName: string | null; placeOfSupply: string | null; modeOfDelivery: string | null
  paymentType: PaymentType; subtotal: number | null; totalLitres: number | null; discount: number | null; tax: number | null
  otherCharges: number | null; grandTotal: number | null; amountInWords: string | null
  lines: ReviewLine[]; fields: Record<string, { state: FieldState; confidence: number | null; note: string | null }>
  checks: { name: string; passed: boolean; message: string }[]; warnings: string[]
}

export const purchasingApi = {
  suppliers: (search?: string) => get<Supplier[]>('/suppliers', { search }),
  supplier: (id: number) => get<Supplier>(`/suppliers/${id}`),
  saveSupplier: (id: number | null, body: SaveSupplier) => (id ? put<Supplier>(`/suppliers/${id}`, body) : post<Supplier>('/suppliers', body)),
  supplierPayments: (id: number) => get<{ id: number; paymentDate: string; amount: number; method: PaymentMethod; chequeNo: string | null; chequeDate: string | null; reference: string | null; note: string | null }[]>(`/suppliers/${id}/payments`),
  paySupplier: (id: number, body: { amount: number; method: PaymentMethod; paymentDate?: string; chequeNo?: string; chequeDate?: string; reference?: string; note?: string }) =>
    post<Supplier>(`/suppliers/${id}/payments`, body),

  invoices: (q: { supplierId?: number; status?: InvoiceStatus; unpaid?: boolean; search?: string; page?: number; pageSize?: number }) =>
    get<Paged<InvoiceListItem>>('/purchase-invoices', { ...q }),
  invoice: (id: number) => get<InvoiceDetail>(`/purchase-invoices/${id}`),
  saveInvoice: (id: number | null, body: SaveInvoice) => (id ? put<InvoiceDetail>(`/purchase-invoices/${id}`, body) : post<InvoiceDetail>('/purchase-invoices', body)),
  post: (id: number) => post<{ invoice: InvoiceDetail; priceReview: PriceReviewItem[] }>(`/purchase-invoices/${id}/post`),
  unpost: (id: number) => post<InvoiceDetail>(`/purchase-invoices/${id}/unpost`),
  deleteDraft: (id: number) => del(`/purchase-invoices/${id}`),
  deleteSupplier: (id: number) => del(`/suppliers/${id}`),

  uploadDocument: (file: File, runOcr: boolean) =>
    upload<{ documentId: number; duplicate: boolean; purchaseInvoiceId: number | null; status: OcrStatus }>('/purchase-invoices/documents', file, undefined, { runOcr }),
  review: (documentId: number) => get<OcrReview>(`/purchase-invoices/documents/${documentId}/review`),
  retryOcr: (documentId: number) => post<void>(`/purchase-invoices/documents/${documentId}/retry`),
}

// Purchase requests: items and quantities we ask a supplier to supply, shared as a branded PDF
export type PurchaseRequestStatus = 'Draft' | 'Sent' | 'Cancelled'
export interface PurchaseRequestListItem {
  id: number; requestNo: string; requestDate: string; supplierId: number; supplierName: string; neededBy: string | null
  status: PurchaseRequestStatus; lineCount: number; totalQuantity: number; createdBy: string | null
}
export interface PurchaseRequestLine {
  id: number; lineNo: number; productId: number | null; productCatalogItemId: number | null; itemName: string; itemCode: string | null
  quantity: number; unit: string | null; description: string | null; stock: number | null
}
export interface PurchaseRequestDetail {
  id: number; requestNo: string; requestDate: string; supplierId: number; supplierName: string; supplierPhone: string | null; supplierEmail: string | null
  neededBy: string | null; status: PurchaseRequestStatus; sentAt: string | null; notes: string | null; createdBy: string | null; createdAt: string
  lines: PurchaseRequestLine[]
}
export interface SavePurchaseRequestLine {
  productId: number | null; productCatalogItemId: number | null; itemName: string | null; quantity: number; unit: string | null; description: string | null
}
export interface SavePurchaseRequest { supplierId: number; requestDate: string | null; neededBy: string | null; notes: string | null; lines: SavePurchaseRequestLine[] }

export const purchaseRequestsApi = {
  list: (q: { status?: PurchaseRequestStatus; supplierId?: number; search?: string; page?: number; pageSize?: number }) =>
    get<Paged<PurchaseRequestListItem>>('/purchase-requests', { ...q }),
  get: (id: number) => get<PurchaseRequestDetail>(`/purchase-requests/${id}`),
  save: (id: number | null, body: SavePurchaseRequest) =>
    (id ? put<PurchaseRequestDetail>(`/purchase-requests/${id}`, body) : post<PurchaseRequestDetail>('/purchase-requests', body)),
  markSent: (id: number) => post<PurchaseRequestDetail>(`/purchase-requests/${id}/sent`),
  cancel: (id: number) => post<PurchaseRequestDetail>(`/purchase-requests/${id}/cancel`),
  remove: (id: number) => del(`/purchase-requests/${id}`),
  pdfPath: (id: number) => `/purchase-requests/${id}/pdf`,
}
