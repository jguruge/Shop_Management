import type { ReactNode } from 'react'
import { DonutChart, LineChart, SimpleBarChart, StackedBarChart, ScaleTypes } from '@carbon/charts-react'
import '@carbon/charts-react/styles.css'
import type { NamedValue, SeriesPoint } from './api'

// Validated categorical order (dataviz validator, light surface): purple 70, cyan 50, magenta 70, yellow 50, green 60.
// Colour follows the series name, never its rank, so filters don't repaint survivors.
export const seriesColors: Record<string, string> = {
  Sales: '#6929c4', 'My sales': '#6929c4', 'Gross profit': '#1192e8',
  Cash: '#6929c4', Card: '#1192e8', BankTransfer: '#9f1853', Cheque: '#b28600', Credit: '#198038',
  'Paid at sale': '#6929c4',
  'Money in': '#6929c4', 'Money out': '#9f1853',
  Collected: '#6929c4', 'New credit': '#9f1853',
  Outstanding: '#6929c4', Overdue: '#9f1853',
  New: '#6929c4', Returning: '#1192e8',
  Discounts: '#9f1853',
  Revenue: '#6929c4', Profit: '#1192e8', Litres: '#1192e8',
}
const fallback = ['#6929c4', '#1192e8', '#9f1853', '#b28600', '#198038']

// Aging is ordered severity: one hue, light → dark
export const agingRamp = ['#ffd6e8', '#ffafd2', '#ff7eb6', '#ee5396', '#d02670', '#9f1853']

const scaleFor = (groups: string[]) =>
  Object.fromEntries(groups.map((g, i) => [g, seriesColors[g] ?? fallback[i % fallback.length]]))

const money = (v: number) => (Math.abs(v) >= 1_000_000 ? `${(v / 1_000_000).toFixed(1)}M` : Math.abs(v) >= 10_000 ? `${(v / 1000).toFixed(0)}k` : Math.abs(v) >= 1000 ? `${(v / 1000).toFixed(1).replace(/\.0$/, '')}k` : String(Math.round(v)))

const base = (title: string, height = '280px') => ({
  title,
  height,
  theme: 'white' as const,
  legend: { alignment: 'left' as const, clickable: true },
  toolbar: { enabled: true },
  grid: { x: { enabled: false }, y: { enabled: true } },
  animations: false,
})

export function TrendChart({ title, data, height }: { title: string; data: SeriesPoint[]; height?: string }) {
  const groups = [...new Set(data.map((d) => d.group))]
  return (
    <LineChart
      data={data.map((d) => ({ group: d.group, date: new Date(d.date + 'T00:00:00'), value: d.value }))}
      options={{
        ...base(title, height),
        axes: {
          bottom: { mapsTo: 'date', scaleType: ScaleTypes.TIME },
          left: { mapsTo: 'value', scaleType: ScaleTypes.LINEAR, ticks: { formatter: (v: number | Date) => money(Number(v)) }, title: 'LKR' },
        },
        curve: 'curveMonotoneX',
        points: { radius: 4 },
        color: { scale: scaleFor(groups) },
        legend: { ...base(title).legend, enabled: groups.length > 1 },
      }}
    />
  )
}

export function StackedTimeBars({ title, data, height }: { title: string; data: SeriesPoint[]; height?: string }) {
  const groups = [...new Set(data.map((d) => d.group))]
  return (
    <StackedBarChart
      data={data.map((d) => ({ group: d.group, date: new Date(d.date + 'T00:00:00'), value: d.value }))}
      options={{
        ...base(title, height),
        axes: {
          bottom: { mapsTo: 'date', scaleType: ScaleTypes.TIME },
          left: { mapsTo: 'value', stacked: true, ticks: { formatter: (v: number | Date) => money(Number(v)) }, title: 'LKR' },
        },
        bars: { maxWidth: 28 },
        color: { scale: scaleFor(groups) },
      }}
    />
  )
}

// One measure per period as bars; losses fall below the baseline
export function TimeBars({ title, data, height }: { title: string; data: SeriesPoint[]; height?: string }) {
  const groups = [...new Set(data.map((d) => d.group))]
  return (
    <SimpleBarChart
      data={data.map((d) => ({ group: d.group, date: new Date(d.date + 'T00:00:00'), value: d.value }))}
      options={{
        ...base(title, height),
        axes: {
          bottom: { mapsTo: 'date', scaleType: ScaleTypes.TIME },
          left: { mapsTo: 'value', ticks: { formatter: (v: number | Date) => money(Number(v)) }, title: 'LKR' },
        },
        bars: { maxWidth: 28 },
        legend: { enabled: false },
        color: { scale: scaleFor(groups) },
      }}
    />
  )
}

export function GroupedTimeBars({ title, data, height }: { title: string; data: SeriesPoint[]; height?: string }) {
  // Two measures on the same scale side by side (never a dual axis)
  return <TrendChart title={title} data={data} height={height} />
}

export function HorizontalBars({ title, data, valueLabel = 'LKR', height, colors }: { title: string; data: NamedValue[]; valueLabel?: string; height?: string; colors?: string[] }) {
  const rows = data.slice(0, 12)
  return (
    <SimpleBarChart
      data={rows.map((d) => ({ group: d.name, value: d.value }))}
      options={{
        ...base(title, height ?? `${Math.max(180, rows.length * 34 + 80)}px`),
        axes: {
          left: { mapsTo: 'group', scaleType: ScaleTypes.LABELS },
          bottom: { mapsTo: 'value', ticks: { formatter: (v: number | Date) => money(Number(v)) }, title: valueLabel },
        },
        legend: { enabled: false },
        bars: { maxWidth: 22 },
        // One measure → one colour unless a ramp is given (aging)
        color: { scale: Object.fromEntries(rows.map((d, i) => [d.name, colors?.[i] ?? '#6929c4'])) },
      }}
    />
  )
}

export function Donut({ title, data, center }: { title: string; data: NamedValue[]; center: string }) {
  return (
    <DonutChart
      data={data.filter((d) => d.value > 0).map((d) => ({ group: d.name, value: d.value }))}
      options={{
        ...base(title, '280px'),
        resizable: true,
        donut: { center: { label: center, numberFormatter: (v: number) => money(v) } },
        pie: { labels: { enabled: false } },
        color: { scale: scaleFor(data.map((d) => d.name)) },
      }}
    />
  )
}

// White card with a title bar, so every chart on the page lines up the same way
export function ChartCard({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="chart-card">
      <h3 className="chart-card__title">{title}</h3>
      <div className="chart-card__body">{children}</div>
    </section>
  )
}
