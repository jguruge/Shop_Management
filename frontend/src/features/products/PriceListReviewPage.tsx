import { useMemo, useState } from 'react'
import {
  ActionableNotification, Button, Checkbox, ContentSwitcher, InlineLoading, InlineNotification, Modal, RadioButton, RadioButtonGroup, Search, Switch, Tag,
} from '@carbon/react'
import { CheckmarkFilled, TrashCan } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { ErrorNotice, PageLoading } from '../../components/States'
import { StatusTag } from '../../components/StatusTag'
import { errorMessage } from '../../lib/api'
import { formatAmount, formatDateTime, formatNumber } from '../../lib/format'
import {
  filterKindLabel, newSellingPrice, priceListApi, type PriceListChange, type PriceListReviewRow, type ProductPriceMode,
} from './api'

type View = 'prices' | 'new' | 'missing' | 'details' | 'all'
const views: { key: View; label: string; test: (c: PriceListChange) => boolean }[] = [
  { key: 'prices', label: 'Price changes', test: (c) => c === 'PriceUp' || c === 'PriceDown' },
  { key: 'new', label: 'New filters', test: (c) => c === 'New' },
  { key: 'missing', label: 'Not in new list', test: (c) => c === 'Missing' },
  { key: 'details', label: 'Details changed', test: (c) => c === 'DetailsChanged' },
  { key: 'all', label: 'All', test: () => true },
]
const changeTag: Record<PriceListChange, { text: string; type: 'red' | 'green' | 'gray' | 'blue' | 'purple' | 'warm-gray' }> = {
  PriceUp: { text: 'Price up', type: 'red' }, PriceDown: { text: 'Price down', type: 'green' }, Same: { text: 'No change', type: 'gray' },
  DetailsChanged: { text: 'Details changed', type: 'purple' }, New: { text: 'New filter', type: 'blue' }, Missing: { text: 'Not in new list', type: 'warm-gray' },
}

export default function PriceListReviewPage() {
  const id = Number(useParams().id)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const review = useQuery({
    queryKey: ['priceListReview', id], queryFn: () => priceListApi.review(id),
    refetchInterval: (q) => (q.state.data?.import.status === 'Reading' ? 2500 : false),
  })
  const [view, setView] = useState<View>('prices')
  const [search, setSearch] = useState('')
  const [mode, setMode] = useState<ProductPriceMode>('SameChange')
  const [updateMin, setUpdateMin] = useState(true)
  const [addNew, setAddNew] = useState(true)
  const [confirming, setConfirming] = useState(false)

  const refresh = () => ['priceListReview', 'priceListImports', 'filterCatalog'].forEach((k) => queryClient.invalidateQueries({ queryKey: [k] }))
  const apply = useMutation({ mutationFn: () => priceListApi.apply(id, { productPrices: mode, updateMinPrice: updateMin, addNewFilters: addNew }),
    onSuccess: () => { setConfirming(false); refresh(); queryClient.invalidateQueries({ queryKey: ['products'] }) } })
  const retry = useMutation({ mutationFn: () => priceListApi.retry(id), onSuccess: refresh })
  const discard = useMutation({ mutationFn: () => priceListApi.discard(id), onSuccess: () => { refresh(); navigate('/products/filters/updates') } })

  const rows = useMemo(() => {
    const test = views.find((v) => v.key === view)!.test
    const words = search.toLowerCase().split(/\s+/).filter(Boolean)
    return (review.data?.rows ?? []).filter((r) => test(r.change) &&
      words.every((w) => `${r.partNo} ${r.makerNo ?? ''} ${r.make} ${r.applications} ${r.products.map((p) => p.name).join(' ')}`.toLowerCase().includes(w)))
  }, [review.data, view, search])

  if (review.isLoading) return <PageLoading />
  if (review.error || !review.data) return <ErrorNotice error={review.error} />
  const { import: imp, summary } = review.data
  const ready = imp.status === 'Ready'
  const ourChanges = review.data.rows.filter((r) => r.change === 'PriceUp' || r.change === 'PriceDown')
    .flatMap((r) => r.products.map((p) => newSellingPrice(mode, p.sellingPrice, r.oldPrice, r.newPrice)))
    .filter((v) => v != null).length

  return (
    <>
      <PageHeader title={<>{imp.fileName} <StatusTag status={imp.status} size="md" /></>}
        crumbs={[{ label: 'Filter finder', to: '/products/filters' }, { label: 'Price list updates', to: '/products/filters/updates' }]}
        description={[imp.brand, imp.edition && `prices from ${imp.edition}`, imp.reader && `read by ${imp.reader}`, `uploaded ${formatDateTime(imp.createdAt)}`].filter(Boolean).join(' · ')}
        actions={imp.status === 'Ready' || imp.status === 'Failed' ? (
          <Button kind="danger--ghost" renderIcon={TrashCan} disabled={discard.isPending} onClick={() => discard.mutate()}>Discard</Button>
        ) : undefined} />

      {imp.status === 'Reading' && (
        <div className="price-review__reading">
          <InlineLoading description="Reading the price list… a few seconds with the built-in reader, 1–3 minutes with the AI agent. You can leave this page." />
        </div>
      )}
      {imp.status === 'Failed' && (
        <ActionableNotification kind="error" inline lowContrast hideCloseButton title="The price list could not be read" subtitle={imp.error ?? ''}
          actionButtonLabel={retry.isPending ? 'Trying…' : 'Try again'} onActionButtonClick={() => retry.mutate()} />
      )}
      {imp.status === 'Applied' && (
        <>
          <InlineNotification kind="success" lowContrast hideCloseButton title={`Applied ${imp.appliedAt ? formatDateTime(imp.appliedAt) : ''}`} subtitle={imp.appliedSummary ?? ''} />
          <p className="form-hint"><Link to="/products/filters">Open the Filter finder</Link> to see the new prices.</p>
        </>
      )}
      {imp.status === 'Discarded' && <InlineNotification kind="warning" lowContrast hideCloseButton title="Discarded — nothing was changed" />}
      {ready && imp.error && <InlineNotification kind="warning" lowContrast hideCloseButton title="Note" subtitle={imp.error} />}

      {ready && (
        <>
          <div className="kpi-grid price-review__kpis">
            <Kpi label="Filters read" value={summary.rows} />
            <Kpi label="Price up" value={summary.priceUp} tone="up" />
            <Kpi label="Price down" value={summary.priceDown} tone="down" />
            <Kpi label="No change" value={summary.same} />
            <Kpi label="New filters" value={summary.new} />
            <Kpi label="Not in new list" value={summary.missing} />
          </div>

          <section className="price-review__apply">
            <div>
              <RadioButtonGroup legendText={`Our selling prices (${summary.productsAffected} of our products have a price change)`} name="pl-mode"
                orientation="vertical" valueSelected={mode} onChange={(v) => setMode(v as ProductPriceMode)}>
                <RadioButton id="m-same" value="SameChange" labelText="Change them by the same % as the list (keeps our margin)" />
                <RadioButton id="m-list" value="ListPrice" labelText="Set them to the new list price" />
                <RadioButton id="m-keep" value="Keep" labelText="Keep our prices — only update the filter list" />
              </RadioButtonGroup>
            </div>
            <div className="price-review__checks">
              <Checkbox id="m-min" labelText="Move minimum prices by the same amount" checked={updateMin} disabled={mode === 'Keep'} onChange={(_e, { checked }) => setUpdateMin(checked)} />
              <Checkbox id="m-new" labelText={`Add the ${summary.new} new filter${summary.new === 1 ? '' : 's'} to the list`} checked={addNew} disabled={summary.new === 0}
                onChange={(_e, { checked }) => setAddNew(checked)} />
              <p className="form-hint">Filters not in the new list keep their old price. Every price change is recorded in each product's price history.</p>
              <Button renderIcon={CheckmarkFilled} onClick={() => setConfirming(true)}>Apply price list</Button>
            </div>
          </section>
        </>
      )}

      {(ready || imp.status === 'Applied') && review.data.rows.length > 0 && (
        <>
          <div className="price-review__toolbar">
            <ContentSwitcher size="md" selectedIndex={views.findIndex((v) => v.key === view)} onChange={({ name }) => setView(name as View)}>
              {views.map((v) => <Switch key={v.key} name={v.key} text={`${v.label} (${review.data!.rows.filter((r) => v.test(r.change)).length})`} />)}
            </ContentSwitcher>
            <Search id="pl-search" size="md" labelText="Search" placeholder="Part no., vehicle or our product" value={search} onChange={(e) => setSearch(e.target.value)} />
          </div>
          <SimpleTable size="sm" rows={rows} rowKey={(r) => `${r.change}-${r.kind}-${r.partNo}-${r.make}`} emptyText="Nothing in this view."
            columns={[
              { key: 'c', header: 'Change', render: (r) => <Tag size="sm" type={changeTag[r.change].type}>{changeTag[r.change].text}</Tag> },
              { key: 'p', header: 'Filter', render: (r) => <><strong>{r.partNo}</strong>{r.makerNo && ` · ${r.makerNo}`}<div className="cell-sub">{filterKindLabel[r.kind]} · {r.make}</div></> },
              { key: 'a', header: 'Fits', render: (r) => <span className="price-review__apps">{r.applications}{r.oldApplications && <small>was: {r.oldApplications}</small>}</span> },
              { key: 'o', header: 'Old list', align: 'end', render: (r) => (r.oldPrice != null ? formatAmount(r.oldPrice) : '—') },
              { key: 'n', header: 'New list', align: 'end', render: (r) => (r.newPrice != null ? <strong>{formatAmount(r.newPrice)}</strong> : '—') },
              { key: '%', header: 'Change', align: 'end', render: (r) => (r.changePercent != null && r.changePercent !== 0
                ? <span className={r.changePercent > 0 ? 'text-negative' : 'text-positive'}>{r.changePercent > 0 ? '+' : ''}{formatNumber(r.changePercent)}%</span> : '—') },
              { key: 'u', header: 'Our product', render: (r) => <OurProducts row={r} mode={ready ? mode : 'Keep'} /> },
            ]} />
        </>
      )}

      <Modal open={confirming} modalHeading="Apply this price list?" primaryButtonText={apply.isPending ? 'Applying…' : 'Apply'} secondaryButtonText="Cancel"
        primaryButtonDisabled={apply.isPending} onRequestClose={() => setConfirming(false)} onRequestSubmit={() => apply.mutate()}>
        {apply.error && <InlineNotification kind="error" title="Not applied" subtitle={errorMessage(apply.error)} lowContrast hideCloseButton />}
        <ul className="plain-list">
          <li>{summary.priceUp + summary.priceDown} list price{summary.priceUp + summary.priceDown === 1 ? '' : 's'} change ({summary.priceUp} up, {summary.priceDown} down)</li>
          <li>{addNew ? `${summary.new} new filter${summary.new === 1 ? '' : 's'} added` : 'New filters are not added'}</li>
          <li>{mode === 'Keep' ? 'Our selling prices stay as they are'
            : `${ourChanges} of our product price${ourChanges === 1 ? '' : 's'} change ${mode === 'ListPrice' ? 'to the new list price' : 'by the same %'}${updateMin ? ', with their minimum prices' : ''}`}</li>
        </ul>
      </Modal>
    </>
  )
}

function Kpi({ label, value, tone }: { label: string; value: number; tone?: 'up' | 'down' }) {
  return (
    <div className={`cds--tile kpi price-review__kpi${tone ? ` is-${tone}` : ''}`}>
      <p className="kpi__label">{label}</p>
      <p className="kpi__value">{formatNumber(value)}</p>
    </div>
  )
}

function OurProducts({ row, mode }: { row: PriceListReviewRow; mode: ProductPriceMode }) {
  if (row.products.length === 0) return <span className="cell-sub">Not stocked</span>
  return (
    <div className="price-review__ours">
      {row.products.map((p) => {
        const next = newSellingPrice(mode, p.sellingPrice, row.oldPrice, row.newPrice)
        return (
          <Link key={p.id} to={`/products/${p.id}`}>
            {p.name}
            <span>LKR {formatAmount(p.sellingPrice)}{next != null && next !== p.sellingPrice && <> → <strong>{formatAmount(next)}</strong></>}</span>
          </Link>
        )
      })}
    </div>
  )
}
