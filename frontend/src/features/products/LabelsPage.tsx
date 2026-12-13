import { useMemo, useState } from 'react'
import { Button, Checkbox, ComboBox, InlineLoading, InlineNotification, NumberInput, Select, SelectItem, Stack, Tile } from '@carbon/react'
import { Add, Printer, TrashCan } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useLocation } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { useDebounced } from '../../components/useDebounced'
import { errorMessage, openPdf } from '../../lib/api'
import { catalogApi, flattenCategories } from '../catalog/api'
import { productsApi, type ProductListItem } from './api'

interface LabelLine { productId: number; name: string; sku: string; copies: number; stockQuantity?: number }
const MAX_LABELS_PER_PRINT = 10_000

export default function LabelsPage() {
  const initial = (useLocation().state as { items?: LabelLine[] } | null)?.items ?? []
  const [lines, setLines] = useState<LabelLine[]>(initial)
  const [size, setSize] = useState('a4grid100')
  const [showPrice, setShowPrice] = useState(true)
  const [showDescription, setShowDescription] = useState(true)
  const [search, setSearch] = useState('')
  const [categoryId, setCategoryId] = useState(0)
  const [typeId, setTypeId] = useState(0)
  const [addingAll, setAddingAll] = useState(false)
  const [notice, setNotice] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const debounced = useDebounced(search)
  const categoryQuery = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const typeQuery = useQuery({ queryKey: ['productTypes'], queryFn: () => catalogApi.types() })
  const categories = useMemo(() => flattenCategories(categoryQuery.data ?? []), [categoryQuery.data])
  const types = (typeQuery.data ?? []).filter((t) => t.isActive && (!categoryId || t.categoryId === categoryId))
  const filter = { search: debounced || undefined, categoryId: categoryId || undefined, productTypeId: typeId || undefined, status: 'Active' as const }
  const results = useQuery({ queryKey: ['products', 'labels', filter], queryFn: () => productsApi.list({ ...filter, pageSize: 20 }) })
  const matchingCount = results.data?.total ?? 0
  const labelCount = size === 'a4grid100'
    ? lines.length * 100
    : lines.reduce((total, line) => total + line.copies, 0)

  const add = (p: ProductListItem | null) => {
    if (!p) return
    setNotice(null)
    setLines((l) => (l.some((x) => x.productId === p.id) ? l : [...l, { productId: p.id, name: p.name, sku: p.sku, copies: 1, stockQuantity: p.stockQuantity }]))
  }

  const addAllMatching = async () => {
    setAddingAll(true)
    setError(null)
    setNotice(null)
    try {
      const pageSize = 500
      const first = await productsApi.list({ ...filter, page: 1, pageSize })
      const all = [...first.items]
      for (let page = 2; page <= Math.ceil(first.total / pageSize); page++) {
        all.push(...(await productsApi.list({ ...filter, page, pageSize })).items)
      }
      const inStock = all.filter((p) => p.stockQuantity > 0)
      const skipped = all.length - inStock.length
      const matchingLines = inStock.map((p) => ({
        productId: p.id, name: p.name, sku: p.sku, stockQuantity: p.stockQuantity,
        copies: Math.min(500, Math.max(1, Math.floor(p.stockQuantity))),
      }))
      setLines((current) => {
        const merged = new Map(current.map((line) => [line.productId, line]))
        for (const line of matchingLines) {
          const currentLine = merged.get(line.productId)
          merged.set(line.productId, currentLine ? { ...currentLine, ...line } : line)
        }
        return [...merged.values()]
      })
      const capped = inStock.filter((p) => p.stockQuantity > 500).length
      setNotice(size === 'a4grid100'
        ? `${matchingLines.length} matching products added${skipped ? `; ${skipped} out-of-stock products skipped` : ''}. Each selected product prints as one full sheet of 100 labels.`
        : `${matchingLines.length} matching products added or set to stock quantity${skipped ? `; ${skipped} out-of-stock products skipped` : ''}${capped ? `; ${capped} quantities capped at 500 labels` : ''}. Adjust copies before printing if needed.`)
    } catch (e) {
      setError(errorMessage(e))
    } finally {
      setAddingAll(false)
    }
  }

  const print = async () => {
    setError(null)
    if (labelCount > MAX_LABELS_PER_PRINT) {
      setError(size === 'a4grid100'
        ? 'A4 full-sheet printing supports up to 100 selected products per print run.'
        : `A print run can contain up to ${MAX_LABELS_PER_PRINT.toLocaleString()} labels. Reduce the copy counts and try again.`)
      return
    }
    try {
      await openPdf('/labels', undefined, { items: lines.map((l) => ({ productId: l.productId, copies: l.copies })), size, showPrice, showDescription })
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  return (
    <>
      <PageHeader title="Print labels" description="Filter products by category and type, add individual items or all matching stock, choose a label size, and print mixed-product sheets." />
      <Stack gap={6}>
        {error && <InlineNotification kind="error" title="Could not print" subtitle={error} lowContrast />}
        {notice && <InlineNotification kind="success" title="Products added" subtitle={notice} lowContrast onClose={() => setNotice(null)} />}
        <Tile>
          <div className="filter-bar">
            <Select id="label-category" labelText="Filter category" value={String(categoryId)} onChange={(e) => { setCategoryId(Number(e.target.value)); setTypeId(0) }}>
              <SelectItem value="0" text="All categories" />
              {categories.map((c) => <SelectItem key={c.id} value={String(c.id)} text={c.label} />)}
            </Select>
            <Select id="label-type" labelText="Filter product type" value={String(typeId)} onChange={(e) => setTypeId(Number(e.target.value))}>
              <SelectItem value="0" text="All product types" />
              {types.map((t) => <SelectItem key={t.id} value={String(t.id)} text={t.name} />)}
            </Select>
            <ComboBox id="find" titleText="Add product" placeholder="Type a name, SKU or part number" items={results.data?.items ?? []}
              itemToString={(p) => (p ? `${p.name} (${p.sku})` : '')} onInputChange={(v) => setSearch(v ?? '')} onChange={({ selectedItem }) => add(selectedItem ?? null)} />
            <Select id="size" labelText="Label size" value={size} onChange={(e) => setSize(e.target.value)}>
              <SelectItem value="50x30" text="50 × 30 mm (thermal)" />
              <SelectItem value="38x25" text="38 × 25 mm (thermal)" />
              <SelectItem value="a4grid100" text="A4 10 × 10 (100 labels per product)" />
              <SelectItem value="a4square" text="A4 tiny square sheet (10 × 11, mixed products)" />
              <SelectItem value="a4compact" text="A4 compact sheet (3 × 11, mixed products)" />
              <SelectItem value="a4" text="A4 standard sheet (3 × 8, mixed products)" />
            </Select>
            <Checkbox id="price" labelText="Show selling price" checked={showPrice} onChange={(_e, { checked }) => setShowPrice(checked)} />
            <Checkbox id="description" labelText="Show description (vehicles it fits)" checked={showDescription} onChange={(_e, { checked }) => setShowDescription(checked)} />
          </div>
          <div className="button-row">
            <Button kind="tertiary" renderIcon={addingAll ? undefined : Add} disabled={addingAll || matchingCount === 0} onClick={addAllMatching}>
              {addingAll ? <InlineLoading description="Adding matching products…" /> : `Add all ${matchingCount} matching with stock quantity`}
            </Button>
            <span className="form-hint">{size === 'a4grid100'
              ? 'Prints one full sheet of 100 labels for each selected product.'
              : 'Each in-stock item is added once; copies start at its current stock quantity and can be edited below.'}</span>
          </div>
        </Tile>
        <SimpleTable rows={lines} rowKey={(l) => l.productId} emptyText="Add products to print labels."
          columns={[
            { key: 'name', header: 'Product', render: (l) => <>{l.name} <span className="cell-sub">{l.sku}</span></> },
            { key: 'stock', header: 'Stock quantity', render: (l) => l.stockQuantity ?? '—' },
            { key: 'copies', header: 'Label copies', width: '10rem', render: (l) => size === 'a4grid100' ? '100 (one sheet)' : (
              <NumberInput id={`c-${l.productId}`} label="" hideLabel min={1} max={500} size="sm" value={l.copies}
                onChange={(_e, { value }) => setLines((all) => all.map((x) => (x.productId === l.productId ? { ...x, copies: Number(value) || 1 } : x)))} />
            ) },
            { key: 'remove', header: '', width: '4rem', render: (l) => <Button kind="ghost" size="sm" hasIconOnly renderIcon={TrashCan} iconDescription="Remove" onClick={() => setLines((all) => all.filter((x) => x.productId !== l.productId))} /> },
          ]} />
        <div><Button renderIcon={Printer} disabled={lines.length === 0 || labelCount > MAX_LABELS_PER_PRINT} onClick={print}>Print {labelCount} labels</Button>
          {labelCount > MAX_LABELS_PER_PRINT && <p className="form-hint">{size === 'a4grid100'
            ? 'Remove products to print 100 or fewer sheets at one time.'
            : 'Reduce the copies to 10,000 labels or fewer for one print run.'}</p>}</div>
      </Stack>
    </>
  )
}
