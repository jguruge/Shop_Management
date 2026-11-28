import { useEffect, useId, useRef, useState, type ReactNode, type KeyboardEvent } from 'react'
import { InlineLoading, Search } from '@carbon/react'
import { useQuery } from '@tanstack/react-query'
import { useDebounced } from './useDebounced'

interface Props<T> {
  id: string
  labelText: string
  placeholder?: string
  size?: 'sm' | 'md' | 'lg'
  queryKey: unknown[]
  fetch: (query: string) => Promise<T[]>
  itemKey: (item: T) => string | number
  renderItem: (item: T) => ReactNode
  onSelect: (item: T) => void
  // Enter with nothing highlighted, e.g. a scanned code
  onEnter?: (query: string, items: T[]) => void
  footer?: { label: ReactNode; onSelect: (query: string) => void }
  emptyText?: string
  autoFocus?: boolean
  // Keep the text after selecting (global search) instead of clearing it
  keepText?: boolean
  isHeading?: (item: T) => boolean
}

// Search box with a dropdown that opens on click and filters as you type (server-side)
export function Typeahead<T>(p: Props<T>) {
  const listId = 'list-' + useId().replace(/:/g, '')
  const [text, setText] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(-1)
  const wrapper = useRef<HTMLDivElement>(null)
  const query = useDebounced(text.trim(), 250)

  const result = useQuery({ queryKey: [...p.queryKey, query], queryFn: () => p.fetch(query), enabled: open, staleTime: 15_000 })
  const items = result.data ?? []
  const selectable = items.map((item, i) => (p.isHeading?.(item) ? -1 : i)).filter((i) => i >= 0)
  const options = selectable.length + (p.footer ? 1 : 0)

  useEffect(() => setActive(-1), [query])

  useEffect(() => {
    const close = (e: MouseEvent) => { if (!wrapper.current?.contains(e.target as Node)) setOpen(false) }
    document.addEventListener('mousedown', close)
    return () => document.removeEventListener('mousedown', close)
  }, [])

  const choose = (item: T) => {
    p.onSelect(item)
    if (!p.keepText) setText('')
    setOpen(false)
    setActive(-1)
  }

  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown') { e.preventDefault(); setOpen(true); setActive((a) => Math.min(a + 1, options - 1)) }
    else if (e.key === 'ArrowUp') { e.preventDefault(); setActive((a) => Math.max(a - 1, -1)) }
    else if (e.key === 'Escape') { setOpen(false); setActive(-1) }
    else if (e.key === 'Enter') {
      e.preventDefault()
      if (active >= 0 && active < selectable.length) choose(items[selectable[active]])
      else if (active === selectable.length && p.footer) { p.footer.onSelect(text.trim()); setOpen(false) }
      else if (p.onEnter && text.trim()) { p.onEnter(text.trim(), items.filter((i) => !p.isHeading?.(i))); if (!p.keepText) setText(''); setOpen(false) }
    }
  }

  return (
    <div className="typeahead" ref={wrapper}>
      <Search id={p.id} labelText={p.labelText} placeholder={p.placeholder} size={p.size ?? 'lg'} value={text} autoFocus={p.autoFocus}
        closeButtonLabelText="Clear" role="combobox" aria-expanded={open} aria-controls={listId} aria-autocomplete="list"
        onFocus={() => setOpen(true)} onClick={() => setOpen(true)} onKeyDown={onKeyDown}
        onChange={(e) => { setText(e.target.value); setOpen(true) }} onClear={() => setText('')} />
      {open && (
        <div className="typeahead__menu" id={listId} role="listbox" onMouseDown={(e) => e.preventDefault()}>
          {result.isLoading && <div className="typeahead__status"><InlineLoading description="Searching…" /></div>}
          {!result.isLoading && items.length === 0 && <div className="typeahead__status">{p.emptyText ?? 'No matches'}</div>}
          {items.map((item, i) => {
            if (p.isHeading?.(item)) return <div key={'h' + p.itemKey(item)} className="typeahead__heading">{p.renderItem(item)}</div>
            const index = selectable.indexOf(i)
            return (
              <div key={p.itemKey(item)} role="option" aria-selected={index === active} className={`typeahead__item${index === active ? ' is-active' : ''}`}
                onMouseEnter={() => setActive(index)} onClick={() => choose(item)}>
                {p.renderItem(item)}
              </div>
            )
          })}
          {p.footer && (
            <div role="option" aria-selected={active === selectable.length} className={`typeahead__item typeahead__footer${active === selectable.length ? ' is-active' : ''}`}
              onMouseEnter={() => setActive(selectable.length)} onClick={() => { p.footer!.onSelect(text.trim()); setOpen(false) }}>
              {p.footer.label}
            </div>
          )}
        </div>
      )}
    </div>
  )
}
