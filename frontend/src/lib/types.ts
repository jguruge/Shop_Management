export interface Paged<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

export type Role = 'Admin' | 'Manager' | 'Cashier'
export type PaymentMethod = 'Cash' | 'Card' | 'BankTransfer' | 'Cheque'
export const paymentMethods: PaymentMethod[] = ['Cash', 'Card', 'BankTransfer', 'Cheque']
