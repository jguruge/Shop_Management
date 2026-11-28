import { useState } from 'react'
import { Button, Dropdown, InlineNotification, TextInput } from '@carbon/react'
import { Add } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { errorMessage } from '../../lib/api'
import { documentsApi, type DocumentCategory } from './api'

// "Which category does this document belong to?" — pick one, or type a new one without leaving the form
export function CategoryField({ id, value, onChange }: { id: string; value: number | null; onChange: (categoryId: number) => void }) {
  const queryClient = useQueryClient()
  const categories = useQuery({ queryKey: ['documentCategories'], queryFn: documentsApi.categories })
  const [adding, setAdding] = useState(false)
  const [name, setName] = useState('')
  const create = useMutation({
    mutationFn: () => documentsApi.saveCategory(null, { name: name.trim() }),
    onSuccess: (c) => {
      queryClient.setQueryData<DocumentCategory[]>(['documentCategories'], (old) => [...(old ?? []), c])
      queryClient.invalidateQueries({ queryKey: ['documentCategories'] })
      onChange(c.id); setAdding(false); setName('')
    },
  })
  const items = categories.data ?? []

  if (adding) return (
    <div className="doc-category">
      <div className="doc-category__new">
        <TextInput id={`${id}-new`} labelText="New category *" placeholder="e.g. Insurance" value={name} maxLength={80} autoFocus
          onChange={(e) => setName(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter' && name.trim()) { e.preventDefault(); create.mutate() } }} />
        <Button size="md" disabled={!name.trim() || create.isPending} onClick={() => create.mutate()}>Add</Button>
        <Button size="md" kind="ghost" onClick={() => { setAdding(false); create.reset() }}>Cancel</Button>
      </div>
      {create.error && <InlineNotification kind="error" title={errorMessage(create.error)} lowContrast hideCloseButton />}
    </div>
  )
  return (
    <div className="doc-category">
      <Dropdown id={id} titleText="Category *" label={categories.isLoading ? 'Loading…' : 'Choose which category it belongs to'} items={items}
        itemToString={(c) => (c ? c.name : '')} selectedItem={items.find((c) => c.id === value) ?? null}
        onChange={({ selectedItem }) => selectedItem && onChange(selectedItem.id)} />
      <Button kind="ghost" size="sm" renderIcon={Add} onClick={() => setAdding(true)}>New category</Button>
    </div>
  )
}
