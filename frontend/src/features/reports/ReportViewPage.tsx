import { useState } from 'react'
import { Button, DatePicker, DatePickerInput, DismissibleTag, NumberInput, Search, Select, SelectItem, Tag } from '@carbon/react'
import { Close, Download, DocumentPdf } from '@carbon/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useParams } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { BrandLetterhead } from '../../components/BrandLetterhead'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { ErrorNotice } from '../../components/States'
import { Typeahead } from '../../components/Typeahead'
import { useDebounced } from '../../components/useDebounced'
import { download, openPdf } from '../../lib/api'
import { addDays, formatAmount, formatDate, formatNumber, todayIso } from '../../lib/format'
import { adminApi } from '../admin/api'
import { catalogApi, flattenCategories } from '../catalog/api'
import { customersApi, type CustomerListItem } from '../customers/api'
import { expensesApi } from '../expenses/api'
import { ProductPicker, type PickedProduct } from '../products/ProductPicker'
import { purchasingApi } from '../purchasing/api'
import { receivablesApi } from '../receivables/api'
import { reportsApi, type ReportColumn, type ReportFilter, type ReportParams } from './api'

const numericTypes: ReportColumn['type'][] = ['money', 'qty', 'number', 'percent']

const cell = (value: string | number | null | undefined, type: ReportColumn['type']) => {
  if (value == null || value === '') return ''
  if (typeof value === 'number') {
    if (type === 'money') return formatAmount(value)
    if (type === 'percent') return `${formatNumber(value)}%`
    return formatNumber(value)
  }
  return type === 'date' && /^\d{4}-\d{2}-\d{2}$/.test(value) ? formatDate(value) : value
}

const firstOfMonth = (iso: string) => iso.slice(0, 8) + '01'
const presets: { label: string; range: () => [string, string] }[] = [
  { label: 'Today', range: () => [todayIso(), todayIso()] },
  { label: '7 days', range: () => [addDays(todayIso(), -6), todayIso()] },
  { label: '30 days', range: () => [addDays(todayIso(), -29), todayIso()] },
  { label: 'This month', range: () => [firstOfMonth(todayIso()), todayIso()] },
  {
    label: 'Last month', range: () => {
      const end = addDays(firstOfMonth(todayIso()), -1)
      return [firstOfMonth(end), end]
    },
  },
  { label: 'This year', range: () => [todayIso().slice(0, 4) + '-01-01', todayIso()] },
]

const saleStatuses = [['Completed', 'Completed'], ['PartiallyReturned', 'Partly returned'], ['Returned', 'Returned'], ['Voided', 'Voided']]
const methods = [['Cash', 'Cash'], ['Card', 'Card'], ['BankTransfer', 'Bank transfer'], ['Cheque', 'Cheque']]
const movementTypes = [['OpeningBalance', 'Opening stock'], ['Purchase', 'Purchase'], ['Sale', 'Sale'], ['SalesReturn', 'Sales return'],
  ['PurchaseReturn', 'Purchase return'], ['Adjustment', 'Adjustment'], ['SaleVoid', 'Sale voided']]
const stockStatuses = [['InStock', 'In stock'], ['Low', 'Low stock'], ['Out', 'Out of stock']]

// Report parameter for each filter
const paramOf: Partial<Record<ReportFilter, keyof ReportParams>> = {
  seller: 'sellerId', customer: 'customerId', product: 'productId', category: 'categoryId', supplier: 'supplierId', alert: 'alertId',
  expenseType: 'expenseTypeId', saleStatus: 'saleStatus', method: 'method', movementType: 'movementType', stockStatus: 'stockStatus', days: 'days',
}

export default function ReportViewPage() {
  const { code = '' } = useParams()
  const { isManager } = useAuth()
  const info = useQuery({ queryKey: ['reports'], queryFn: reportsApi.list }).data?.find((r) => r.code === code)
  const has = (f: ReportFilter) => !!info?.filters.includes(f)

  const defaults: ReportParams = { from: addDays(todayIso(), -29), to: todayIso(), days: 90 }
  const [params, setParams] = useState<ReportParams>(defaults)
  const [searchText, setSearchText] = useState('')
  const search = useDebounced(searchText.trim(), 350)
  const [customer, setCustomer] = useState<{ id: number; name: string } | null>(null)
  const [product, setProduct] = useState<PickedProduct | null>(null)
  const set = <K extends keyof ReportParams>(k: K, v: ReportParams[K]) => setParams((p) => ({ ...p, [k]: v }))

  // Only send what this report understands, so exports match the screen
  const query: ReportParams = {}
  if (has('from')) { query.from = params.from; query.to = params.to }
  for (const f of info?.filters ?? []) {
    const key = paramOf[f]
    if (key && params[key] !== undefined) (query as Record<string, unknown>)[key] = params[key]
  }
  if (search) query.search = search

  const report = useQuery({ queryKey: ['report', code, query], queryFn: () => reportsApi.run(code, query), enabled: !!info, placeholderData: keepPreviousData })
  const settings = useQuery({ queryKey: ['settings'], queryFn: adminApi.settings, staleTime: 300_000 })
  const sellers = useQuery({ queryKey: ['reportSellers'], queryFn: reportsApi.sellers, enabled: has('seller') && isManager })
  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree(), enabled: has('category') })
  const suppliers = useQuery({ queryKey: ['suppliers'], queryFn: () => purchasingApi.suppliers(), enabled: has('supplier') })
  const expenseTypes = useQuery({ queryKey: ['expenseTypes'], queryFn: expensesApi.types, enabled: has('expenseType') })
  const alerts = useQuery({ queryKey: ['weeklyAlerts'], queryFn: receivablesApi.weeklyAlerts, enabled: has('alert') })

  const r = report.data
  const shop = settings.data?.shop
  const activeCount = (info?.filters ?? []).filter((f) => f !== 'days' && paramOf[f] && params[paramOf[f]!] !== undefined).length + (search ? 1 : 0)
  const clearAll = () => {
    setParams((p) => ({ from: p.from, to: p.to, days: 90 }))
    setCustomer(null); setProduct(null); setSearchText('')
  }
  const exportQuery = { ...query }

  const moneyTotals = r?.totals ? r.columns.filter((c) => c.type === 'money' && typeof r.totals![c.key] === 'number').slice(0, 3) : []
  const preset = presets.find((p) => { const [f, t] = p.range(); return f === params.from && t === params.to })?.label

  const selectFilter = (f: ReportFilter, label: string, options: (readonly [string | number, string])[] | undefined, all: string) => {
    const key = paramOf[f]!
    return (
      <Select id={`f-${f}`} labelText={label} value={String(params[key] ?? '')} size="md"
        onChange={(e) => {
          const v = e.target.value
          set(key, (v === '' ? undefined : ['saleStatus', 'method', 'movementType', 'stockStatus'].includes(f) ? v : Number(v)) as never)
        }}>
        <SelectItem value="" text={all} />
        {options?.map(([value, text]) => <SelectItem key={value} value={value} text={text} />)}
      </Select>
    )
  }

  return (
    <>
      <PageHeader title={<>{info?.title ?? 'Report'} {info && <Tag type="blue" size="md">{info.number}</Tag>}</>}
        description={info?.description} crumbs={[{ label: 'Reports', to: '/reports' }]}
        actions={<>
          <Button kind="tertiary" renderIcon={Download} onClick={() => download(`/reports/${code}`, `${code}-${todayIso()}.csv`, { ...exportQuery, format: 'csv' })}>Excel (CSV)</Button>
          <Button renderIcon={DocumentPdf} onClick={() => openPdf(`/reports/${code}`, { ...exportQuery, format: 'pdf' })}>Download PDF</Button>
        </>} />

      {/* Filters */}
      <section className="report-filters" aria-label="Report filters">
        <div className="report-filters__row">
          <Search id="report-row-search" labelText="Search in this report" placeholder="Search any column — name, number, customer…" size="lg"
            value={searchText} onChange={(e) => setSearchText(e.target.value)} />
          {activeCount > 0 && <Button kind="ghost" renderIcon={Close} onClick={clearAll}>Clear filters ({activeCount})</Button>}
        </div>

        {has('from') && (
          <div className="report-filters__period">
            <div className="report-filters__presets" role="group" aria-label="Quick periods">
              {presets.map((p) => (
                <Button key={p.label} size="sm" kind={preset === p.label ? 'primary' : 'ghost'}
                  onClick={() => { const [from, to] = p.range(); setParams((x) => ({ ...x, from, to })) }}>{p.label}</Button>
              ))}
            </div>
            <DatePicker datePickerType="range" dateFormat="Y-m-d" value={[params.from!, params.to!]}
              onChange={(d: Date[]) => setParams((p) => ({ ...p, from: d[0]?.toLocaleDateString('en-CA') ?? p.from, to: d[1]?.toLocaleDateString('en-CA') ?? p.to }))}>
              <DatePickerInput id="rf" labelText="From" placeholder="yyyy-mm-dd" size="md" />
              <DatePickerInput id="rt" labelText="To" placeholder="yyyy-mm-dd" size="md" />
            </DatePicker>
          </div>
        )}

        <div className="report-filters__grid">
          {has('customer') && (customer ? (
            <div className="report-filters__chosen">
              <p className="cds--label">Customer</p>
              <DismissibleTag type="blue" size="md" text={customer.name} title="Remove customer filter"
                onClose={() => { setCustomer(null); set('customerId', undefined) }} />
            </div>
          ) : (
            <Typeahead<CustomerListItem> id="f-customer" labelText="Customer" placeholder="All customers — click or type"
              queryKey={['customers', 'reportFilter']} fetch={async (q) => (await customersApi.list({ search: q, pageSize: 20 })).items}
              itemKey={(c) => c.id} onSelect={(c) => { setCustomer({ id: c.id, name: c.name }); set('customerId', c.id) }}
              renderItem={(c) => <div className="typeahead-row"><div><strong>{c.name}</strong><div className="typeahead-row__meta">{c.code} · {c.mobile}</div></div></div>} />
          ))}
          {has('seller') && isManager && selectFilter('seller', 'Seller', sellers.data?.map((s) => [s.id, s.name] as const), 'All sellers')}
          {has('product') && (
            <ProductPicker id="f-product" label="Product" size="md" value={product}
              onChange={(p) => { setProduct(p); set('productId', p?.id) }} />
          )}
          {has('category') && selectFilter('category', 'Category', flattenCategories(tree.data ?? []).map((c) => [c.id, c.label] as const), 'All categories')}
          {has('supplier') && selectFilter('supplier', 'Supplier', suppliers.data?.map((s) => [s.id, s.name] as const), 'All suppliers')}
          {has('expenseType') && selectFilter('expenseType', 'Expense type', expenseTypes.data?.map((t) => [t.id, t.name] as const), 'All types')}
          {has('saleStatus') && selectFilter('saleStatus', 'Sale status', saleStatuses.map(([v, t]) => [v, t] as const), 'Any status')}
          {has('method') && selectFilter('method', 'Payment method', methods.map(([v, t]) => [v, t] as const), 'Any method')}
          {has('movementType') && selectFilter('movementType', 'Movement type', movementTypes.map(([v, t]) => [v, t] as const), 'All movements')}
          {has('stockStatus') && selectFilter('stockStatus', 'Stock level', stockStatuses.map(([v, t]) => [v, t] as const), 'Any stock level')}
          {has('days') && (
            <NumberInput id="f-days" label="Not sold for (days)" min={1} size="md" value={params.days ?? 90}
              onChange={(_e, { value }) => set('days', Number(value) || 90)} />
          )}
          {has('alert') && (
            <Select id="f-alert" labelText="Week" size="md" value={params.alertId ?? ''} onChange={(e) => set('alertId', e.target.value ? Number(e.target.value) : undefined)}>
              <SelectItem value="" text="Latest week" />
              {alerts.data?.map((a) => <SelectItem key={a.id} value={a.id} text={`Week ending ${formatDate(a.weekEnding)}`} />)}
            </Select>
          )}
        </div>
      </section>

      {report.error && <ErrorNotice error={report.error} />}

      {/* The report, laid out like the printed PDF */}
      <article className={`report-doc${report.isFetching ? ' is-refreshing' : ''}`}>
        <BrandLetterhead shop={shop} />

        <div className="report-doc__title">
          <div>
            <h2>{r?.title ?? info?.title}</h2>
            {r?.subtitle && <p>{r.subtitle}</p>}
          </div>
          {info && <span className="report-doc__ref">{info.number}</span>}
        </div>

        {r && r.filters.length > 0 && (
          <div className="report-doc__filters">
            <strong>Filters</strong>
            {r.filters.map((f) => <span key={f.label}>{f.label}: <b>{f.value}</b></span>)}
          </div>
        )}

        {r && (
          <div className="report-doc__summary">
            <div className="report-doc__kpi is-accent"><span>Records</span><strong>{formatNumber(r.rows.length)}</strong></div>
            {moneyTotals.map((c) => (
              <div key={c.key} className="report-doc__kpi"><span>{c.label}</span><strong>LKR {formatAmount(Number(r.totals![c.key]))}</strong></div>
            ))}
          </div>
        )}

        <SimpleTable size="md" loading={report.isLoading} emptyText={search || activeCount ? 'No records match these filters.' : 'No records for this period.'}
          rows={r ? [...r.rows, ...(r.totals && r.rows.length ? [{ ...r.totals, __total: 1 }] : [])] : undefined}
          rowKey={(row) => JSON.stringify(row)} rowClassName={(row) => ('__total' in row ? 'row-total' : undefined)}
          columns={(r?.columns ?? []).map((c) => ({
            key: c.key, header: c.label, align: numericTypes.includes(c.type) ? 'end' as const : 'start' as const,
            render: (row: Record<string, string | number | null>) => cell(row[c.key], c.type),
          }))} />

        <footer className="report-doc__footer">
          <span>{shop?.name}{shop?.phone && ` · ${shop.phone}`} · Computer-generated report</span>
          {r && <span>{r.rows.length} record{r.rows.length === 1 ? '' : 's'}</span>}
        </footer>
      </article>
    </>
  )
}
