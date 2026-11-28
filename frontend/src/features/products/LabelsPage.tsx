import { useState } from 'react'
import { Button, Checkbox, ComboBox, InlineNotification, NumberInput, Select, SelectItem, Stack, Tile } from '@carbon/react'
import { Printer, TrashCan } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useLocation } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { useDebounced } from '../../components/useDebounced'
import { errorMessage, openPdf } from '../../lib/api'
import { productsApi, type ProductListItem } from './api'

interface LabelLine { productId: number; name: string; sku: string; copies: number }

export default function LabelsPage() {
  const initial = (useLocation().state as { items?: LabelLine[] } | null)?.items ?? []
  const [lines, setLines] = useState<LabelLine[]>(initial)
  const [size, setSize] = useState('50x30')
  const [showPrice, setShowPrice] = useState(true)
  const [showDescription, setShowDescription] = useState(true)
  const [search, setSearch] = useState('')
  const [error, setError] = useState<string | null>(null)
  const debounced = useDebounced(search)
  const results = useQuery({ queryKey: ['products', 'labels', debounced], queryFn: () => productsApi.list({ search: debounced, pageSize: 20 }), })

  const add = (p: ProductListItem | null) => {
    if (!p) return
    setLines((l) => (l.some((x) => x.productId === p.id) ? l : [...l, { productId: p.id, name: p.name, sku: p.sku, copies: 1 }]))
  }

  const print = async () => {
    setError(null)
    try {
      await openPdf('/labels', undefined, { items: lines.map((l) => ({ productId: l.productId, copies: l.copies })), size, showPrice, showDescription })
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  return (
    <>
      <PageHeader title="Print labels" description="Shelf and product labels with your logo, the price and the description — for spare parts, the vehicles they fit." />
      <Stack gap={6}>
        {error && <InlineNotification kind="error" title="Could not print" subtitle={error} lowContrast />}
        <Tile>
          <div className="filter-bar">
            <ComboBox id="find" titleText="Add product" placeholder="Type a name, SKU or part number" items={results.data?.items ?? []}
              itemToString={(p) => (p ? `${p.name} (${p.sku})` : '')} onInputChange={(v) => setSearch(v ?? '')} onChange={({ selectedItem }) => add(selectedItem ?? null)} />
            <Select id="size" labelText="Label size" value={size} onChange={(e) => setSize(e.target.value)}>
              <SelectItem value="50x30" text="50 × 30 mm (thermal)" />
              <SelectItem value="38x25" text="38 × 25 mm (thermal)" />
              <SelectItem value="a4" text="A4 sheet (3 × 8)" />
            </Select>
            <Checkbox id="price" labelText="Show selling price" checked={showPrice} onChange={(_e, { checked }) => setShowPrice(checked)} />
            <Checkbox id="description" labelText="Show description (vehicles it fits)" checked={showDescription} onChange={(_e, { checked }) => setShowDescription(checked)} />
          </div>
        </Tile>
        <SimpleTable rows={lines} rowKey={(l) => l.productId} emptyText="Add products to print labels."
          columns={[
            { key: 'name', header: 'Product', render: (l) => <>{l.name} <span className="cell-sub">{l.sku}</span></> },
            { key: 'copies', header: 'Copies', width: '10rem', render: (l) => (
              <NumberInput id={`c-${l.productId}`} label="" hideLabel min={1} max={500} size="sm" value={l.copies}
                onChange={(_e, { value }) => setLines((all) => all.map((x) => (x.productId === l.productId ? { ...x, copies: Number(value) || 1 } : x)))} />
            ) },
            { key: 'remove', header: '', width: '4rem', render: (l) => <Button kind="ghost" size="sm" hasIconOnly renderIcon={TrashCan} iconDescription="Remove" onClick={() => setLines((all) => all.filter((x) => x.productId !== l.productId))} /> },
          ]} />
        <div><Button renderIcon={Printer} disabled={lines.length === 0} onClick={print}>Print {lines.reduce((s, l) => s + l.copies, 0)} labels</Button></div>
      </Stack>
    </>
  )
}
