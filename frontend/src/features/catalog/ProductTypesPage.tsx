import { useState } from 'react'
import { Button, Checkbox, ComboBox, InlineNotification, Modal, Stack, Tag, TextInput } from '@carbon/react'
import { Add } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { RowActions } from '../../components/RowActions'
import { SimpleTable } from '../../components/SimpleTable'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { errorMessage } from '../../lib/api'
import { catalogApi, flattenCategories, type ProductType, type SaveProductType } from './api'

export function ProductTypeModal({ open, id, initial, onClose, onSaved }: { open: boolean; id: number | null; initial: SaveProductType; onClose: () => void; onSaved: (id: number) => void }) {
  const [form, setForm] = useState(initial)
  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const flat = flattenCategories(tree.data ?? [])
  const save = useMutation({ mutationFn: () => catalogApi.saveType(id, form), onSuccess: (t) => onSaved(t.id) })
  const flag = (k: 'tracksExpiry' | 'hasWarranty' | 'hasVehicleCompatibility' | 'isActive', label: string) =>
    <Checkbox id={k} labelText={label} checked={form[k]} onChange={(_e, { checked }) => setForm({ ...form, [k]: checked })} />
  return (
    <Modal open={open} modalHeading={id ? 'Edit product type' : 'New product type'} primaryButtonText={id ? 'Update type' : 'Create type'} secondaryButtonText="Cancel"
      primaryButtonDisabled={!form.name || !form.categoryId || save.isPending} onRequestClose={onClose} onRequestSubmit={() => save.mutate()}>
      <Stack gap={5}>
        {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
        <TextInput id="tn" labelText="Name" placeholder="e.g. Engine Oil, Brake Pad" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />
        <ComboBox id="tc" titleText="Category" items={flat} itemToString={(c) => c?.label ?? ''} selectedItem={flat.find((c) => c.id === form.categoryId) ?? null}
          onChange={({ selectedItem }) => setForm({ ...form, categoryId: selectedItem?.id ?? 0 })} />
        <TextInput id="td" labelText="Description" value={form.description ?? ''} onChange={(e) => setForm({ ...form, description: e.target.value })} />
        {flag('tracksExpiry', 'Tracks batch / expiry (lubricants)')}
        {flag('hasWarranty', 'Has warranty (batteries)')}
        {flag('hasVehicleCompatibility', 'Has vehicle compatibility (spare parts)')}
        {flag('isActive', 'Active')}
      </Stack>
    </Modal>
  )
}

export default function ProductTypesPage() {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const selectedCategoryId = Number(searchParams.get('categoryId')) || 0
  const queryClient = useQueryClient()
  const [adding, setAdding] = useState(() => selectedCategoryId > 0)
  const types = useQuery({ queryKey: ['productTypes', 'all'], queryFn: () => catalogApi.types(true) })
  const [editing, setEditing] = useState<ProductType | null>(null)
  const remove = useConfirmDelete<ProductType>({ what: 'product type', name: (t) => t.name, remove: (t) => catalogApi.deleteType(t.id), invalidate: ['productTypes'],
    note: 'Types used by products can’t be deleted — mark them inactive instead.' })
  return (
    <>
      <PageHeader title="Product types & attributes" description="A type is the template that decides which attributes a product has (e.g. viscosity for engine oil)"
        actions={<Button renderIcon={Add} onClick={() => setAdding(true)}>New product type</Button>} />
      <SimpleTable rows={types.data} loading={types.isLoading} rowKey={(t) => t.id} onRowClick={(t) => navigate(`/config/types/${t.id}`)}
        columns={[
          { key: 'n', header: 'Type', render: (t) => <><strong>{t.name}</strong>{!t.isActive && <Tag size="sm" type="cool-gray">Inactive</Tag>}</> },
          { key: 'c', header: 'Category', render: (t) => t.categoryName },
          { key: 'a', header: 'Attributes', render: (t) => <span className="cell-sub">{t.attributes.filter((a) => a.isActive).map((a) => a.name).join(', ')}</span> },
          { key: 'f', header: 'Flags', render: (t) => <>{t.tracksExpiry && <Tag size="sm">Expiry</Tag>}{t.hasWarranty && <Tag size="sm">Warranty</Tag>}{t.hasVehicleCompatibility && <Tag size="sm">Vehicles</Tag>}</> },
          { key: 'p', header: 'Products', align: 'end', render: (t) => t.productCount },
          { key: 'x', header: '', width: '7rem', render: (t) => <RowActions name={t.name} onEdit={() => setEditing(t)} onDelete={() => remove.ask(t)} /> },
        ]} />
      {remove.modal}
      {editing && <ProductTypeModal open id={editing.id} initial={{ name: editing.name, description: editing.description, categoryId: editing.categoryId, tracksExpiry: editing.tracksExpiry,
        hasWarranty: editing.hasWarranty, hasVehicleCompatibility: editing.hasVehicleCompatibility, isActive: editing.isActive }}
        onClose={() => setEditing(null)} onSaved={() => { setEditing(null); queryClient.invalidateQueries({ queryKey: ['productTypes'] }) }} />}
      {adding && <ProductTypeModal open id={null} initial={{ name: '', description: '', categoryId: selectedCategoryId, tracksExpiry: false, hasWarranty: false, hasVehicleCompatibility: false, isActive: true }}
        onClose={() => setAdding(false)} onSaved={(id) => { setAdding(false); queryClient.invalidateQueries({ queryKey: ['productTypes'] }); navigate(`/config/types/${id}`) }} />}
    </>
  )
}
