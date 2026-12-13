import { useEffect, useState } from 'react'
import {
  Button, Checkbox, Column, ComboBox, Dropdown, Grid, InlineLoading, InlineNotification, Search, Select, SelectItem, Stack, Tag, TextArea, TextInput, Tile,
} from '@carbon/react'
import { Add, Checkmark, ChevronDown, DocumentPdf, TrashCan } from '@carbon/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Highlight } from '../../components/Highlight'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { useDebounced } from '../../components/useDebounced'
import { errorMessage, openPdf } from '../../lib/api'
import { formatAmount, formatNumber, todayIso } from '../../lib/format'
import { catalogApi, flattenCategories } from '../catalog/api'
import { productsApi, type ProductListItem } from './api'

interface Item { id: number; name: string; sku: string; type: string | null; unit: string | null; min: number | null; max: number; cost: number | null }

// The item name always prints; these are optional
const columns: { key: string; label: string }[] = [
  { key: 'sku', label: 'Code / SKU' }, { key: 'brand', label: 'Brand' }, { key: 'type', label: 'Product type' }, { key: 'category', label: 'Category' },
  { key: 'unit', label: 'Unit' }, { key: 'description', label: 'Description (vehicles it fits)' },
  { key: 'min', label: 'Minimum price' }, { key: 'max', label: 'Maximum price' }, { key: 'garage', label: 'Garage / wholesale price' },
  { key: 'cost', label: 'Cost Price' },
]
const PAGE = 50
const STORE = 'priceList.draft'

const toItem = (p: ProductListItem): Item => ({ id: p.id, name: p.name, sku: p.sku, type: p.productType ?? p.category, unit: p.unit, min: p.minSellingPrice, max: p.sellingPrice, cost: p.costPrice })

// The list being built is kept in this browser so it survives a reload (per device only)
function loadDraft(): { items: Item[]; cols: string[] } {
  try {
    const d = JSON.parse(localStorage.getItem(STORE) ?? 'null')
    if (d && Array.isArray(d.items) && Array.isArray(d.cols)) return { ...d, cols: [...new Set([...d.cols, 'cost'])] }
  } catch { /* storage unavailable */ }
  return { items: [], cols: ['sku', 'unit', 'min', 'max', 'cost'] }
}

// Generate price list: pick items (by category, type or search), choose the columns, print a branded PDF
export default function PriceListPage() {
  const draft = useState(loadDraft)[0]
  const [items, setItems] = useState<Item[]>(draft.items)
  const [cols, setCols] = useState<string[]>(draft.cols)
  const [title, setTitle] = useState('Price list')
  const [issueDate, setIssueDate] = useState(todayIso())
  const [validUntil, setValidUntil] = useState('')
  const [groupBy, setGroupBy] = useState('type')
  const [notes, setNotes] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    try { localStorage.setItem(STORE, JSON.stringify({ items, cols })) } catch { /* storage unavailable */ }
  }, [items, cols])

  // ---- finder
  const [text, setText] = useState('')
  const [categoryId, setCategoryId] = useState(0)
  const [typeId, setTypeId] = useState(0)
  const [limit, setLimit] = useState(PAGE)
  const search = useDebounced(text.trim(), 250)
  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const categories = [{ id: 0, label: 'All categories' }, ...flattenCategories(tree.data ?? [])]
  const types = useQuery({ queryKey: ['productTypes'], queryFn: () => catalogApi.types() })
  const typeItems = (types.data ?? []).filter((t) => t.isActive && (!categoryId || t.categoryId === categoryId))
  const query = { search: search || undefined, categoryId: categoryId || undefined, productTypeId: typeId || undefined, status: 'Active' as const, sort: 'name' }
  const results = useQuery({ queryKey: ['priceListFinder', query, limit], queryFn: () => productsApi.list({ ...query, pageSize: limit }), placeholderData: keepPreviousData })
  const found = results.data?.items ?? []
  const total = results.data?.total ?? 0
  const chosen = new Set(items.map((i) => i.id))
  const words = search.split(/\s+/).filter(Boolean)
  const reset = () => setLimit(PAGE)

  const add = (ps: ProductListItem[]) => setItems((cur) => [...cur, ...ps.filter((p) => !cur.some((c) => c.id === p.id)).map(toItem)])
  const addAll = async () => {
    setBusy(true); setError(null)
    try { add((await productsApi.list({ ...query, pageSize: 500 })).items) } catch (e) { setError(errorMessage(e)) } finally { setBusy(false) }
  }
  const toggleCol = (key: string, on: boolean) => setCols((c) => (on ? columns.map((x) => x.key).filter((k) => k === key || c.includes(k)) : c.filter((k) => k !== key)))

  const generate = async () => {
    setError(null); setBusy(true)
    try {
      await openPdf('/price-sheets/pdf', undefined, {
        productIds: items.map((i) => i.id), title: title.trim() || null, issueDate: issueDate || null, validUntil: validUntil || null,
        notes: notes.trim() || null, columns: cols, groupBy,
      })
    } catch (e) { setError(errorMessage(e)) } finally { setBusy(false) }
  }

  return (
    <>
      <PageHeader title="Generate price list" description="Add the items, choose which columns to print, and get a price list PDF with your logo."
        actions={<Button renderIcon={DocumentPdf} disabled={items.length === 0 || busy} onClick={generate}>
          {busy ? 'Working…' : `Generate PDF (${formatNumber(items.length)} item${items.length === 1 ? '' : 's'})`}</Button>} />
      <Stack gap={6}>
        {error && <InlineNotification kind="error" title="Could not generate" subtitle={error} lowContrast onClose={() => setError(null)} />}

        <Tile>
          <h3 className="pl-heading">Price list details</h3>
          <Grid narrow>
            <Column sm={4} md={4} lg={6}>
              <TextInput id="pl-title" labelText="Title" placeholder="e.g. Lubricant price list — November 2026" value={title} maxLength={120} onChange={(e) => setTitle(e.target.value)} />
            </Column>
            <Column sm={2} md={2} lg={3}><TextInput id="pl-issue" type="date" labelText="Issue date" value={issueDate} onChange={(e) => setIssueDate(e.target.value)} /></Column>
            <Column sm={2} md={2} lg={3}><TextInput id="pl-valid" type="date" labelText="Valid until (optional)" min={issueDate} value={validUntil} onChange={(e) => setValidUntil(e.target.value)} /></Column>
            <Column sm={4} md={4} lg={4}>
              <Select id="pl-group" labelText="Group items by" value={groupBy} onChange={(e) => setGroupBy(e.target.value)}>
                <SelectItem value="type" text="Product type" /><SelectItem value="category" text="Category" /><SelectItem value="none" text="No grouping" />
              </Select>
            </Column>
            <Column sm={4} md={8} lg={16}>
              <TextArea id="pl-notes" labelText="Notes (optional, printed at the end)" rows={2} placeholder="e.g. Prices include VAT. Bulk discounts available on request." value={notes} maxLength={1000} onChange={(e) => setNotes(e.target.value)} />
            </Column>
          </Grid>
        </Tile>

        <Tile>
          <h3 className="pl-heading">Columns in the PDF</h3>
          <div className="pl-columns">
            <Checkbox id="pl-col-name" labelText="Item name (always)" checked disabled />
            {columns.map((c) => <Checkbox key={c.key} id={`pl-col-${c.key}`} labelText={c.label} checked={cols.includes(c.key)} onChange={(_e, { checked }) => toggleCol(c.key, checked)} />)}
          </div>
        </Tile>

        <Tile className="item-finder-tile">
          <h3 className="pl-heading">Add items</h3>
          <div className="item-finder">
            <div className="item-finder__controls">
              <Dropdown id="pl-category" titleText="Category" label="All categories" items={categories} itemToString={(c) => c?.label ?? ''}
                selectedItem={categories.find((c) => c.id === categoryId) ?? categories[0]} onChange={({ selectedItem }) => { setCategoryId(selectedItem?.id ?? 0); setTypeId(0); reset() }} />
              <ComboBox id="pl-type" titleText="Product type" placeholder={categoryId ? 'All types in this category' : 'All product types'} items={typeItems}
                itemToString={(t) => t?.name ?? ''} selectedItem={typeItems.find((t) => t.id === typeId) ?? null}
                onChange={({ selectedItem }) => { setTypeId(selectedItem?.id ?? 0); if (selectedItem && !categoryId) setCategoryId(selectedItem.categoryId); reset() }} />
              <Button kind="tertiary" renderIcon={Add} disabled={busy || total === 0} onClick={addAll}>Add all {formatNumber(Math.min(total, 500))} matching</Button>
            </div>
            <Search id="pl-search" size="lg" labelText="Search items" placeholder="Search by name, code or part number" value={text} onChange={(e) => { setText(e.target.value); reset() }} />
            <div className={`item-finder__results${results.isFetching ? ' is-refreshing' : ''}`}>
              {results.isLoading ? <div className="item-finder__status"><InlineLoading description="Searching…" /></div>
                : found.length === 0 ? <div className="item-finder__status">No products match.</div>
                : found.map((p) => {
                  const on = chosen.has(p.id)
                  return (
                    <div key={p.id} className={`item-finder__item${on ? ' is-added' : ''}`}>
                      <div className="item-finder__name">
                        <strong><Highlight text={p.name} words={words} /></strong>
                        <div className="item-finder__meta">
                          <span>{p.sku}</span>{(p.productType ?? p.category) && <span>{p.productType ?? p.category}</span>}
                          <span>Max {formatAmount(p.sellingPrice)}{p.minSellingPrice != null && ` · Min ${formatAmount(p.minSellingPrice)}`}</span>
                        </div>
                      </div>
                      <Button kind={on ? 'tertiary' : 'primary'} size="sm" renderIcon={on ? Checkmark : Add} disabled={on} onClick={() => add([p])}>{on ? 'Added' : 'Add'}</Button>
                    </div>
                  )
                })}
            </div>
            {found.length > 0 && (
              <div className="item-finder__more">
                <span>Showing {formatNumber(found.length)} of {formatNumber(total)}</span>
                {found.length < total && limit < 500 && (
                  <Button kind="tertiary" size="sm" renderIcon={ChevronDown} disabled={results.isFetching} onClick={() => setLimit((l) => Math.min(l + PAGE, 500))}>Show more</Button>
                )}
              </div>
            )}
          </div>
        </Tile>

        <SimpleTable title={`Items on the price list (${formatNumber(items.length)})`} description="Printed in this order, grouped as chosen above." size="sm"
          rows={items} rowKey={(i) => i.id} emptyText="No items yet — add them above."
          toolbar={items.length > 0 && <Button kind="ghost" size="sm" renderIcon={TrashCan} onClick={() => setItems([])}>Clear all</Button>}
          columns={[
            { key: 'n', header: 'Item', render: (i) => <><strong>{i.name}</strong><div className="cell-sub">{i.sku}</div></> },
            { key: 't', header: 'Type', render: (i) => (i.type ? <Tag size="sm" type="blue">{i.type}</Tag> : '—') },
            { key: 'u', header: 'Unit', render: (i) => i.unit ?? '—' },
            { key: 'mi', header: 'Minimum', align: 'end', render: (i) => formatAmount(i.min) },
            { key: 'ma', header: 'Maximum', align: 'end', render: (i) => <strong>{formatAmount(i.max)}</strong> },
            { key: 'co', header: 'Cost Price', align: 'end', render: (i) => formatAmount(i.cost) },
            { key: 'x', header: '', width: '4rem', render: (i) => <Button kind="ghost" size="sm" hasIconOnly renderIcon={TrashCan} iconDescription="Remove"
              onClick={() => setItems((cur) => cur.filter((x) => x.id !== i.id))} /> },
          ]} />
      </Stack>
    </>
  )
}
