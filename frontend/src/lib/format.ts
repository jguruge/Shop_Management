const money = new Intl.NumberFormat('en-LK', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const number = new Intl.NumberFormat('en-LK', { maximumFractionDigits: 3 })
const compact = new Intl.NumberFormat('en-LK', { notation: 'compact', maximumFractionDigits: 1 })

export const formatMoney = (value: number | null | undefined) => (value == null ? '—' : `LKR ${money.format(value)}`)
export const formatAmount = (value: number | null | undefined) => (value == null ? '—' : money.format(value))
export const formatNumber = (value: number | null | undefined) => (value == null ? '—' : number.format(value))
export const formatCompact = (value: number) => compact.format(value)

const dateFmt = new Intl.DateTimeFormat('en-GB', { day: '2-digit', month: 'short', year: 'numeric', timeZone: 'Asia/Colombo' })
const dateTimeFmt = new Intl.DateTimeFormat('en-GB', {
  day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit', timeZone: 'Asia/Colombo',
})

// DateOnly values arrive as "yyyy-MM-dd"; timestamps as ISO UTC
export function formatDate(value: string | null | undefined) {
  if (!value) return '—'
  const date = value.length === 10 ? new Date(value + 'T00:00:00+05:30') : new Date(value)
  return Number.isNaN(date.getTime()) ? value : dateFmt.format(date)
}

export function formatDateTime(value: string | null | undefined) {
  return value ? dateTimeFmt.format(new Date(value)) : '—'
}

// Today's date in Colombo as yyyy-MM-dd
export function todayIso() {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Colombo' }).format(new Date())
}

export function addDays(iso: string, days: number) {
  const d = new Date(iso + 'T00:00:00Z')
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

export const roleLabel = (role: string) => (role === 'Cashier' ? 'Seller' : role)

export const splitWords = (value: string) => value.replace(/([a-z])([A-Z])/g, '$1 $2')

export const whatsAppLink = (mobile: string, text: string) => {
  const digits = mobile.replace(/\D/g, '')
  const intl = digits.startsWith('0') ? '94' + digits.slice(1) : digits
  return `https://wa.me/${intl}?text=${encodeURIComponent(text)}`
}
