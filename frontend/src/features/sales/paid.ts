import type { SaleDetail } from './api'

// Paid in full (at the till or later) and still a real sale: shows the PAID stamp, like the printed slip
export const isFullyPaid = (s: Pick<SaleDetail, 'total' | 'balanceAmount' | 'isFreeOfCharge' | 'status'>) =>
  s.total > 0 && s.balanceAmount <= 0 && !s.isFreeOfCharge && (s.status === 'Completed' || s.status === 'PartiallyReturned')
