import { useState } from 'react'
import { ComboBox } from '@carbon/react'
import { useQuery } from '@tanstack/react-query'
import { useDebounced } from '../../components/useDebounced'
import { productsApi } from './api'

export interface PickedProduct { id: number; name: string; sku: string; unit?: string | null }

interface Props {
  id: string
  label?: string
  value: PickedProduct | null
  onChange: (p: PickedProduct | null) => void
  suggestions?: PickedProduct[]
  warn?: boolean
  warnText?: string
  invalid?: boolean
  size?: 'sm' | 'md' | 'lg'
}

// Product search box; OCR suggestions are listed first until the user types
export function ProductPicker({ id, label = 'Product', value, onChange, suggestions = [], warn, warnText, invalid, size = 'sm' }: Props) {
  const [text, setText] = useState('')
  const debounced = useDebounced(text)
  const results = useQuery({ queryKey: ['products', 'picker', debounced], queryFn: () => productsApi.list({ search: debounced, pageSize: 15 }), })
  const found: PickedProduct[] = results.data?.items.map((p) => ({ id: p.id, name: p.name, sku: p.sku, unit: p.unit })) ?? []
  const items = [...(debounced.length > 1 || suggestions.length === 0 ? found : suggestions), ...(value && ![...found, ...suggestions].some((x) => x.id === value.id) ? [value] : [])]

  return (
    <ComboBox id={id} titleText={label} size={size} placeholder="Search product" items={items} selectedItem={value}
      itemToString={(p) => (p ? `${p.name} (${p.sku})` : '')} onInputChange={(v) => setText(v ?? '')}
      onChange={({ selectedItem }) => onChange(selectedItem ?? null)} warn={warn} warnText={warnText} invalid={invalid} invalidText="Choose a product" />
  )
}
