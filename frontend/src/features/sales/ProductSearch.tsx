import { useEffect, useMemo, useRef, useState, type KeyboardEvent } from 'react'
import { Button, InlineLoading, Tag } from '@carbon/react'
import { Camera, Close, Search as SearchIcon } from '@carbon/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Highlight } from '../../components/Highlight'
import { useDebounced } from '../../components/useDebounced'
import { formatMoney, formatNumber } from '../../lib/format'
import { catalogApi, type Category } from '../catalog/api'
import { productsApi, type ProductListItem } from '../products/api'

// Flat list of active categories, in display order (categories may still have children in old data)
function flatten(tree: Category[]): Category[] {
  return tree.filter((c) => c.isActive).flatMap((c) => [c, ...flatten(c.children)])
}

interface Props {
  onPick: (productId: number) => void
  onCode: (code: string, matches: ProductListItem[]) => void
  onCamera: () => void
  // How many of each product are already on the bill
  inBill: Map<number, number>
  // Changes whenever the page wants the cursor back in the search box (after a dialog closes, a sale completes…)
  focusSignal: number
}

// POS product search: type or scan, pick from the dropdown (it opens over the page, the bill below stays put)
export function ProductSearch({ onPick, onCode, onCamera, inBill, focusSignal }: Props) {
  const [text, setText] = useState('')
  const [categoryId, setCategoryId] = useState<number | null>(null)
  const [open, setOpen] = useState(false)
  // -1 = nothing chosen with the arrow keys: Enter then looks the text up as a code (scanner)
  const [active, setActive] = useState(-1)
  const input = useRef<HTMLInputElement>(null)
  const box = useRef<HTMLDivElement>(null)
  const list = useRef<HTMLDivElement>(null)
  const search = useDebounced(text.trim(), 200)

  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const categories = useMemo(() => flatten(tree.data ?? []), [tree.data])
  const selected = categories.find((c) => c.id === categoryId)
  const browsing = search.length > 0 || categoryId !== null
  const results = useQuery({
    queryKey: ['products', 'pos', categoryId, search],
    queryFn: () => productsApi.list({ search: search || undefined, status: 'Active', pageSize: 30, sort: 'name', categoryId: categoryId ?? undefined }),
    enabled: browsing,
    placeholderData: keepPreviousData,
  })
  const items = browsing ? results.data?.items ?? [] : []
  const words = search.split(/\s+/).filter(Boolean)
  const showList = open && browsing

  const focus = () => input.current?.focus()
  // A dialog that just closed (e.g. choosing the selling unit) hands focus back after it unmounts, so take it a moment later
  useEffect(() => {
    focus()
    const t = setTimeout(focus, 120)
    return () => clearTimeout(t)
  }, [focusSignal])
  useEffect(() => setActive(-1), [search, categoryId])

  // F2 or "/" jumps back to the search box from anywhere on the page
  useEffect(() => {
    const onKey = (e: globalThis.KeyboardEvent) => {
      const typing = e.target instanceof HTMLElement && /^(INPUT|TEXTAREA|SELECT)$/.test(e.target.tagName)
      if (e.key === 'F2' || (e.key === '/' && !typing)) { e.preventDefault(); focus(); input.current?.select(); setOpen(true) }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])

  // Clicking anywhere else closes the dropdown
  useEffect(() => {
    const close = (e: MouseEvent) => { if (box.current && !box.current.contains(e.target as Node)) setOpen(false) }
    document.addEventListener('mousedown', close)
    return () => document.removeEventListener('mousedown', close)
  }, [])

  // Keep the highlighted row in view while moving with the arrow keys
  useEffect(() => {
    if (active >= 0) list.current?.querySelectorAll<HTMLElement>('.pos-result')[active]?.scrollIntoView({ block: 'nearest' })
  }, [active])

  // Adding clears the search and closes the dropdown, ready for the next item
  const pick = (p: ProductListItem) => {
    onPick(p.id)
    setText('')
    setOpen(false)
    focus()
  }

  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown' && items.length) { e.preventDefault(); setOpen(true); setActive((i) => Math.min(i + 1, items.length - 1)) }
    else if (e.key === 'ArrowUp' && items.length) { e.preventDefault(); setActive((i) => Math.max(i - 1, -1)) }
    else if (e.key === 'Escape') { if (text) setText(''); else setOpen(false); setActive(-1) }
    else if (e.key === 'Enter') {
      e.preventDefault()
      const value = text.trim()
      if (active >= 0 && items[active]) pick(items[active])
      else if (value) { onCode(value, items); setText(''); setOpen(false) }
    }
  }

  return (
    <div className="product-search" ref={box}>
      <div className="pos-search">
        <div className="pos-search__anchor">
          <div className="pos-search__box">
            <SearchIcon size={20} className="pos-search__icon" />
            <input ref={input} id="product-search" className="pos-search__input" autoFocus autoComplete="off" spellCheck={false}
              role="combobox" aria-expanded={showList} aria-controls="pos-results" aria-label="Scan or search products"
              aria-activedescendant={active >= 0 && items[active] ? `pos-r-${items[active].id}` : undefined}
              placeholder={selected ? `Search in ${selected.name}…` : 'Scan a label, or type a name, part no., 15W-40, Hiace…'}
              value={text} onFocus={() => setOpen(true)} onChange={(e) => { setText(e.target.value); setOpen(true) }} onKeyDown={onKeyDown} />
            {text && <Button kind="ghost" size="sm" hasIconOnly renderIcon={Close} iconDescription="Clear (Esc)" onClick={() => { setText(''); focus() }} />}
            {results.isFetching && browsing && <InlineLoading className="pos-search__busy" />}
          </div>

          {showList && (
            <div id="pos-results" ref={list} className={`pos-dropdown${results.isFetching ? ' is-refreshing' : ''}`} role="listbox" aria-label="Products">
              {results.isLoading ? <p className="pos-results__status">Searching…</p>
                : items.length === 0 ? <p className="pos-results__status">No products found{search && <> for “{search}”</>}{selected && <> in {selected.name}</>}.</p>
                : items.map((p, i) => {
                  const qty = inBill.get(p.id) ?? 0
                  const out = p.stockStatus === 'Out'
                  return (
                    <button key={p.id} id={`pos-r-${p.id}`} type="button" role="option" aria-selected={i === active} tabIndex={-1}
                      className={`pos-result${i === active ? ' is-active' : ''}${qty ? ' is-in-bill' : ''}${out ? ' is-out' : ''}`}
                      onMouseEnter={() => setActive(i)} onClick={() => pick(p)}>
                      <span className="pos-result__main">
                        <span className="pos-result__name"><Highlight text={p.name} words={words} /></span>
                        <span className="pos-result__meta">
                          <Highlight text={p.sku} words={words} />{p.brand && ` · ${p.brand}`}{p.shelfLocation && ` · Shelf ${p.shelfLocation}`}
                        </span>
                        {p.sellUnits.length > 0 && (
                          <span className="pos-result__units">
                            Sold as: {[`1 ${p.unit ?? 'unit'} ${formatMoney(p.sellingPrice)}`, ...p.sellUnits.map((u) => `${u.label} ${formatMoney(u.sellingPrice)}`)].join(' · ')}
                          </span>
                        )}
                      </span>
                      <span className="pos-result__side">
                        <span className="pos-result__price">{formatMoney(p.sellingPrice)}{p.unit === 'L' && <small> / L</small>}</span>
                        <span className="pos-result__tags">
                          {out ? <Tag type="red" size="sm">Out of stock</Tag>
                            : <Tag type={p.stockStatus === 'Low' ? 'magenta' : 'green'} size="sm">{formatNumber(p.stockQuantity)} {p.unit ?? ''}</Tag>}
                          {qty > 0 && <Tag type="blue" size="sm">In bill ×{formatNumber(qty)}</Tag>}
                        </span>
                      </span>
                    </button>
                  )
                })}
            </div>
          )}
        </div>
        <Button kind="tertiary" size="lg" hasIconOnly renderIcon={Camera} iconDescription="Scan with camera" onClick={onCamera} />
      </div>

      {categories.length > 0 && (
        <div className="pos-chips" role="toolbar" aria-label="Category">
          <button type="button" className={`pos-chip${categoryId === null ? ' is-on' : ''}`} onClick={() => { setCategoryId(null); setOpen(false); focus() }}>All</button>
          {categories.map((c) => (
            <button key={c.id} type="button" className={`pos-chip${c.id === categoryId ? ' is-on' : ''}`}
              onClick={() => { const next = c.id === categoryId ? null : c.id; setCategoryId(next); setOpen(next !== null); focus() }}>
              {c.name} <span className="pos-chip__count">{c.productCount}</span>
            </button>
          ))}
        </div>
      )}

    </div>
  )
}
