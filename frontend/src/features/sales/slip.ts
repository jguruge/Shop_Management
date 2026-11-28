import { fetchBlob } from '../../lib/api'
import { formatAmount, formatDate, formatDateTime, whatsAppLink } from '../../lib/format'
import type { SaleDetail } from './api'

// Plain-text bill slip for WhatsApp (WhatsApp shows *text* in bold)
export function slipText(s: SaleDetail, shopName: string) {
  const lines = [
    `*${shopName}*`,
    `Bill ${s.saleNo} · ${formatDateTime(s.saleDate)}`,
    s.customerName ? `Customer: ${s.customerName}` : null,
    s.vehicleNo ? `Vehicle: ${s.vehicleNo}` : null,
    '',
    ...s.items.map((i) => `${i.productName} × ${Number(i.quantity)}${(i.unitLabel ?? i.unitSymbol) ? ' ' + (i.unitLabel ?? i.unitSymbol) : ''} = ${formatAmount(i.lineTotal)}`),
    '',
    s.discount > 0 ? `Discount: ${formatAmount(s.discount)}` : null,
    s.isFreeOfCharge ? '*FREE OF CHARGE*' : `*Total: LKR ${formatAmount(s.total)}*`,
    ...s.payments.map((p) => `Paid (${p.method === 'BankTransfer' ? 'Bank transfer' : p.method}): LKR ${formatAmount(p.amount)}`),
    s.balanceAmount > 0 ? `*Balance: LKR ${formatAmount(s.balanceAmount)}*${s.dueDate ? ` (due ${formatDate(s.dueDate)})` : ''}` : null,
    s.customerOutstanding && s.customerOutstanding > 0 ? `Your total outstanding: LKR ${formatAmount(s.customerOutstanding)}` : null,
    s.notes ? `Note: ${s.notes}` : null,
    '',
    'Thank you!',
  ]
  return lines.filter((l) => l !== null).join('\n')
}

// Phones: share the PDF slip through the share sheet (pick WhatsApp).
// Computers: save the PDF and open the WhatsApp chat with the slip as text.
export async function sendSlipOnWhatsApp(s: SaleDetail, mobile: string, shopName: string): Promise<'shared' | 'opened'> {
  const text = slipText(s, shopName)
  const blob = await fetchBlob(`/sales/${s.id}/receipt.pdf`)
  const file = new File([blob], `${s.saleNo}.pdf`, { type: 'application/pdf' })
  // Share sheet on phones/tablets only; on computers WhatsApp Web/desktop opens with the text instead
  const touch = window.matchMedia('(pointer: coarse)').matches
  if (touch && navigator.canShare?.({ files: [file] })) {
    try {
      await navigator.share({ files: [file], text, title: `Bill ${s.saleNo}` })
      return 'shared'
    } catch (e) {
      if (e instanceof DOMException && e.name === 'AbortError') return 'shared'
    }
  }
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = `${s.saleNo}.pdf`
  a.click()
  setTimeout(() => URL.revokeObjectURL(url), 10_000)
  window.open(whatsAppLink(mobile, text), '_blank')
  return 'opened'
}
