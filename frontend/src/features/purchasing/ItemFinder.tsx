import { useState } from 'react'
import { Button, ComboBox, ContentSwitcher, Dropdown, InlineLoading, Search, Switch, Tag } from '@carbon/react'
import { Add, Checkmark, ChevronDown } from '@carbon/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Highlight } from '../../components/Highlight'
import { useDebounced } from '../../components/useDebounced'
import { formatNumber } from '../../lib/format'
import { catalogApi, flattenCategories, productCatalogApi } from '../catalog/api'
import { productsApi } from '../products/api'

// One thing that can go on a purchase request: a product we stock, or a name from Product creation we don't stock yet
export type FoundItem =
  | { kind: 'product'; id: number; name: string; code: string; unit: string | null; stock: number; group: string | null }
  | { kind: 'listed'; id: number; name: string; code: string | null; unit: null; stock: null; group: string }

type Source = 'all' | 'product' | 'listed'
const sources: { id: Source; label: string }[] = [
  { id: 'all', label: 'All items' }, { id: 'product', label: 'Our products' }, { id: 'listed', label: 'Not stocked yet' },
]

interface Props {
  // How many of each item are already on the request, keyed "product:12" / "listed:34"
  added: Map<string, number>
  onAdd: (item: FoundItem) => void
  onAddTyped: (name: string) => void
}

const PAGE = 50
const MAX = 500

export const itemKey = (i: { kind: string; id: number }) => `${i.kind}:${i.id}`

// Category + search panel that lists whole product names; "Add" puts the item on the request
export function ItemFinder({ added, onAdd, onAddTyped }: Props) {
  const [text, setText] = useState('')
  const [categoryId, setCategoryId] = useState(0)
  const [typeId, setTypeId] = useState(0)
  const [source, setSource] = useState<Source>('all')
  // How many of each kind to load; Show more adds another page
  const [limit, setLimit] = useState(PAGE)
  const search = useDebounced(text.trim(), 250)
  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const categories = [{ id: 0, label: 'All categories' }, ...flattenCategories(tree.data ?? [])]
  const types = useQuery({ queryKey: ['productTypes'], queryFn: () => catalogApi.types() })
  // Product types of the chosen category only
  const typeItems = (types.data ?? []).filter((t) => t.isActive && (!categoryId || t.categoryId === categoryId))
  const cat = categoryId || undefined
  const type = typeId || undefined
  const reset = () => setLimit(PAGE)

  const results = useQuery({
    queryKey: ['purchaseRequestFinder', source, cat, type, search, limit],
    placeholderData: keepPreviousData,
    queryFn: async (): Promise<{ items: FoundItem[]; total: number }> => {
      const [products, listed] = await Promise.all([
        source === 'listed' ? null : productsApi.list({ search: search || undefined, categoryId: cat, productTypeId: type, pageSize: limit, sort: 'name' }),
        // A listed name that is already registered shows up as our product instead
        source === 'product' ? null : productCatalogApi.list({ search: search || undefined, categoryId: cat, productTypeId: type, notRegistered: true, pageSize: limit }),
      ])
      return {
        total: (products?.total ?? 0) + (listed?.total ?? 0),
        items: [
          ...(products?.items ?? []).map((p) => ({ kind: 'product' as const, id: p.id, name: p.name, code: p.sku, unit: p.unit, stock: p.stockQuantity, group: p.productType ?? p.category })),
          ...(listed?.items ?? []).map((i) => ({ kind: 'listed' as const, id: i.id, name: i.name, code: i.code, unit: null, stock: null, group: i.productTypeName })),
        ],
      }
    },
  })
  const items = results.data?.items ?? []
  const total = results.data?.total ?? 0
  const words = search.split(/\s+/).filter(Boolean)

  return (
    <section className="item-finder" aria-label="Add items">
      <div className="item-finder__controls">
        <Dropdown id="if-category" titleText="Category" label="All categories" items={categories} itemToString={(c) => c?.label ?? ''}
          selectedItem={categories.find((c) => c.id === categoryId) ?? categories[0]}
          onChange={({ selectedItem }) => { setCategoryId(selectedItem?.id ?? 0); setTypeId(0); reset() }} />
        <ComboBox id="if-type" titleText="Product type" placeholder={categoryId ? 'All types in this category' : 'All product types'} items={typeItems}
          itemToString={(t) => t?.name ?? ''} selectedItem={typeItems.find((t) => t.id === typeId) ?? null}
          onChange={({ selectedItem }) => { setTypeId(selectedItem?.id ?? 0); if (selectedItem && !categoryId) setCategoryId(selectedItem.categoryId); reset() }} />
        <div className="item-finder__source">
          <span className="cds--label">Show</span>
          <ContentSwitcher size="md" selectedIndex={sources.findIndex((s) => s.id === source)} onChange={({ name }) => { setSource(name as Source); reset() }}>
            {sources.map((s) => <Switch key={s.id} name={s.id} text={s.label} />)}
          </ContentSwitcher>
        </div>
      </div>
      <Search id="if-search" size="lg" labelText="Search items" placeholder="Search by name, code or vehicle — e.g. Delo 15W-40, 6201, Hiace hub"
        value={text} onChange={(e) => { setText(e.target.value); reset() }} />

      <div className={`item-finder__results${results.isFetching ? ' is-refreshing' : ''}`} role="list">
        {results.isLoading ? <div className="item-finder__status"><InlineLoading description="Searching…" /></div>
          : items.length === 0 ? <div className="item-finder__status">No items match{search && ` “${search}”`}.</div>
          : items.map((i) => {
            const count = added.get(itemKey(i)) ?? 0
            return (
              <div key={itemKey(i)} role="listitem" className={`item-finder__item${count ? ' is-added' : ''}`}>
                <div className="item-finder__name">
                  <strong><Highlight text={i.name} words={words} /></strong>
                  <div className="item-finder__meta">
                    {i.code && <span><Highlight text={i.code} words={words} /></span>}
                    {i.group && <span>{i.group}</span>}
                    {i.kind === 'product'
                      ? <Tag size="sm" type={i.stock > 0 ? 'green' : 'red'}>{i.stock > 0 ? `${formatNumber(i.stock)} ${i.unit ?? ''} in stock` : 'Out of stock'}</Tag>
                      : <Tag size="sm" type="purple">Not stocked yet</Tag>}
                  </div>
                </div>
                <Button kind={count ? 'tertiary' : 'primary'} size="sm" renderIcon={count ? Checkmark : Add} onClick={() => onAdd(i)}>
                  {count ? `Added ×${formatNumber(count)} — add 1` : 'Add'}
                </Button>
              </div>
            )
          })}
      </div>
      {items.length > 0 && (
        <div className="item-finder__more">
          <span>Showing {formatNumber(items.length)} of {formatNumber(total)} item{total === 1 ? '' : 's'}</span>
          {items.length < total && limit < MAX && (
            <Button kind="tertiary" size="sm" renderIcon={ChevronDown} disabled={results.isFetching} onClick={() => setLimit((l) => Math.min(l + PAGE, MAX))}>
              {results.isFetching ? 'Loading…' : 'Show more'}
            </Button>
          )}
          {items.length < total && limit >= MAX && <span>— type in the search box or pick a type to narrow it down</span>}
        </div>
      )}
      {search && (
        <Button kind="ghost" size="sm" renderIcon={Add} onClick={() => { onAddTyped(search); setText('') }}>
          Not listed? Add “{search}” as a typed item
        </Button>
      )}
    </section>
  )
}
