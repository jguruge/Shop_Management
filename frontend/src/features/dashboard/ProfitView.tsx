import { useState } from 'react'
import { Column, ContentSwitcher, Dropdown, Grid, Link, Switch, Tag } from '@carbon/react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { KpiTile } from '../../components/Kpi'
import { SimpleTable } from '../../components/SimpleTable'
import { ErrorNotice, PageLoading } from '../../components/States'
import { Typeahead } from '../../components/Typeahead'
import { formatAmount, formatDate, formatNumber } from '../../lib/format'
import { catalogApi, flattenCategories } from '../catalog/api'
import { productsApi, type ProductListItem } from '../products/api'
import { dashboardApi, type Kpi, type ProductProfit, type ProfitPeriodKind } from './api'
import { ChartCard, HorizontalBars, TimeBars } from './charts'

const kinds: { id: ProfitPeriodKind; label: string; noun: string; column: string }[] = [
  { id: 'day', label: 'Daily', noun: 'day', column: 'Day' },
  { id: 'week', label: 'Weekly', noun: 'week', column: 'Week' },
  { id: 'month', label: 'Monthly', noun: 'month', column: 'Month' },
]

const monthFmt = new Intl.DateTimeFormat('en-GB', { month: 'long', year: 'numeric' })
function periodLabel(start: string, kind: ProfitPeriodKind) {
  if (kind === 'month') return monthFmt.format(new Date(start + 'T00:00:00'))
  if (kind === 'week') return `Week of ${formatDate(start)}`
  return formatDate(start)
}

const sorts: { id: keyof ProductProfit; label: string }[] = [
  { id: 'profit', label: 'Highest profit' },
  { id: 'revenue', label: 'Highest sales' },
  { id: 'marginPercent', label: 'Highest margin %' },
  { id: 'quantity', label: 'Most sold' },
]

const signed = (v: number) => <span className={v < 0 ? 'text-negative' : undefined}>{formatAmount(v)}</span>
const margin = (m: number | null) => (m == null ? '—' : <span className={m < 0 ? 'text-negative' : undefined}>{formatNumber(m)}%</span>)

function Tiles({ kpis }: { kpis: Kpi[] }) {
  return <div className="kpi-grid">{kpis.map((k) => <KpiTile key={k.key} label={k.label} value={k.value} previous={k.previous} format={k.format} />)}</div>
}

// Profit = what the customer paid for each line (after discounts and returns) − the product's cost price when it was sold
export function ProfitView({ from, to }: { from: string; to: string }) {
  const navigate = useNavigate()
  const [kind, setKind] = useState<ProfitPeriodKind | null>(null)
  const [product, setProduct] = useState<{ id: number; name: string } | null>(null)
  const [categoryId, setCategoryId] = useState<number | null>(null)
  const [search, setSearch] = useState('')
  const [sort, setSort] = useState(sorts[0])

  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const categoryItems = [{ id: 0, label: 'All categories' }, ...flattenCategories(tree.data ?? [])]
  const q = useQuery({
    queryKey: ['dashboard', 'profit', from, to, kind, product?.id, categoryId],
    queryFn: () => dashboardApi.profit({ from, to, period: kind ?? undefined, productId: product?.id, categoryId: categoryId ?? undefined }),
    placeholderData: keepPreviousData,
  })

  if (q.isLoading) return <PageLoading />
  if (q.error || !q.data) return <ErrorNotice error={q.error} />
  const d = q.data
  const { noun, column } = kinds.find((k) => k.id === d.period)!
  const sold = d.periods.filter((p) => p.bills > 0).reverse()
  const text = search.trim().toLowerCase()
  const products = d.products
    .filter((p) => !text || p.name.toLowerCase().includes(text) || p.sku.toLowerCase().includes(text) || p.category.toLowerCase().includes(text))
    .sort((a, b) => Number(b[sort.id] ?? -Infinity) - Number(a[sort.id] ?? -Infinity))
  const scope = d.productName ?? d.categoryName

  return (
    <div className="profit-view">
      <h3 className="profit-view__heading">At a glance{scope && ` — ${scope}`}</h3>
      <Tiles kpis={d.quick} />

      <div className="filter-bar profit-view__filters">
        <div className="profit-view__kind">
          <span className="cds--label">Show profit by</span>
          <ContentSwitcher size="sm" selectedIndex={kinds.findIndex((k) => k.id === d.period)} onChange={({ name }) => setKind(name as ProfitPeriodKind)}>
            {kinds.map((k) => <Switch key={k.id} name={k.id} text={k.label} />)}
          </ContentSwitcher>
        </div>
        <Dropdown id="profit-cat" titleText="Category" label="All categories" size="sm" items={categoryItems} itemToString={(i) => i?.label ?? ''}
          selectedItem={categoryItems.find((c) => c.id === (categoryId ?? 0))} onChange={({ selectedItem }) => setCategoryId(selectedItem?.id || null)} />
        <div className="profit-view__product">
          {product ? (
            <>
              <span className="cds--label">Product</span>
              <Tag type="blue" filter onClose={() => setProduct(null)} title="Show all products">{product.name}</Tag>
            </>
          ) : (
            <Typeahead<ProductListItem> id="profit-product" labelText="Product" size="sm" placeholder="All products — type to pick one"
              queryKey={['products', 'profit', categoryId]}
              fetch={async (s) => (await productsApi.list({ search: s, pageSize: 20, sort: 'name', categoryId: categoryId ?? undefined })).items}
              itemKey={(p) => p.id} onSelect={(p) => setProduct({ id: p.id, name: p.name })}
              renderItem={(p) => <div><strong>{p.name}</strong><div className="typeahead-row__meta">{p.sku}{p.brand && ` · ${p.brand}`}</div></div>} />
          )}
        </div>
      </div>

      <Tiles kpis={d.kpis} />

      <Grid narrow className="chart-grid">
        <Column sm={4} md={8} lg={d.productName ? 16 : 10}>
          <ChartCard title={`Gross profit per ${noun}`}>
            <TimeBars title="" data={d.periods.map((p) => ({ date: p.start, group: 'Gross profit', value: p.profit }))} />
          </ChartCard>
        </Column>
        {!d.productName && (
          <Column sm={4} md={8} lg={6}><ChartCard title="Gross profit by category"><HorizontalBars title="" data={d.byCategory} /></ChartCard></Column>
        )}
        <Column sm={4} md={8} lg={16}>
          <SimpleTable title={`Profit by ${noun}`} description="Newest first. Only periods with sales are listed." size="sm"
            rows={sold} rowKey={(p) => p.start} emptyText="No sales in this period."
            columns={[
              { key: 'p', header: column, render: (p) => periodLabel(p.start, d.period) },
              { key: 'b', header: 'Bills', align: 'end', render: (p) => p.bills },
              { key: 'r', header: 'Sales', align: 'end', render: (p) => formatAmount(p.revenue) },
              { key: 'c', header: 'Cost', align: 'end', render: (p) => formatAmount(p.cost) },
              { key: 'g', header: 'Gross profit', align: 'end', render: (p) => <strong>{signed(p.profit)}</strong> },
              { key: 'm', header: 'Margin', align: 'end', render: (p) => margin(p.marginPercent) },
            ]} />
        </Column>
        {!d.productName && (
          <Column sm={4} md={8} lg={16}>
            <SimpleTable title="Profit by product" description="Click a product to see its profit over time." size="sm"
              rows={products} rowKey={(p) => p.productId} emptyText={text ? 'No product matches your search.' : 'No products sold in this period.'}
              onRowClick={(p) => { setProduct({ id: p.productId, name: p.name }); window.scrollTo({ top: 0, behavior: 'smooth' }) }}
              search={{ value: search, onChange: setSearch, placeholder: 'Search product, code or category' }}
              toolbar={<Dropdown id="profit-sort" titleText="" hideLabel label="Sort" size="sm" type="inline" items={sorts} itemToString={(s) => s?.label ?? ''}
                selectedItem={sort} onChange={({ selectedItem }) => selectedItem && setSort(selectedItem)} />}
              columns={[
                { key: 'n', header: 'Product', render: (p) => <>
                  <Link href={`/products/${p.productId}`} onClick={(e) => { e.preventDefault(); e.stopPropagation(); navigate(`/products/${p.productId}`) }}>{p.name}</Link>
                  <div className="cell-sub">{p.sku} · {p.category}</div></> },
                { key: 'q', header: 'Qty sold', align: 'end', render: (p) => `${formatNumber(p.quantity)} ${p.unit ?? ''}` },
                { key: 'r', header: 'Sales', align: 'end', render: (p) => formatAmount(p.revenue) },
                { key: 'c', header: 'Cost', align: 'end', render: (p) => formatAmount(p.cost) },
                { key: 'g', header: 'Gross profit', align: 'end', render: (p) => <strong>{signed(p.profit)}</strong> },
                { key: 'm', header: 'Margin', align: 'end', render: (p) => margin(p.marginPercent) },
              ]} />
          </Column>
        )}
      </Grid>
    </div>
  )
}
