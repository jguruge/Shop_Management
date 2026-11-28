import { Tile } from '@carbon/react'
import { ArrowDown, ArrowUp } from '@carbon/icons-react'
import { formatMoney, formatNumber } from '../lib/format'

interface Props {
  label: string
  value: number
  previous?: number | null
  format?: 'money' | 'percent' | 'number'
  tone?: 'default' | 'warning' | 'danger'
  // For figures where up is bad (overdue, expenses)
  invert?: boolean
}

export function KpiTile({ label, value, previous, format = 'money', tone = 'default', invert }: Props) {
  const text = format === 'money' ? formatMoney(value) : format === 'percent' ? `${formatNumber(value)}%` : formatNumber(value)
  const change = previous != null && previous !== 0 ? ((value - previous) / Math.abs(previous)) * 100 : null
  const good = change == null ? null : invert ? change < 0 : change > 0
  return (
    <Tile className={`kpi kpi--${tone}`}>
      <p className="kpi__label">{label}</p>
      <p className="kpi__value">{text}</p>
      {change != null && (
        <p className={`kpi__change ${good ? 'is-good' : 'is-bad'}`}>
          {change >= 0 ? <ArrowUp size={12} /> : <ArrowDown size={12} />} {Math.abs(change).toFixed(1)}% vs previous period
        </p>
      )}
    </Tile>
  )
}
