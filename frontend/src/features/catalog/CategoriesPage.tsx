import { useState } from 'react'
import { Button, Checkbox, InlineNotification, Modal, NumberInput, Stack, TextInput, Tag } from '@carbon/react'
import { Add, ArrowRight, Edit, TrashCan } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { PageLoading } from '../../components/States'
import { RowActions } from '../../components/RowActions'
import { SimpleTable } from '../../components/SimpleTable'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { errorMessage } from '../../lib/api'
import { catalogApi, type Category, type SaveCategory } from './api'

export default function CategoriesPage() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const tree = useQuery({ queryKey: ['categories', 'all'], queryFn: () => catalogApi.tree(true) })
  const [selected, setSelected] = useState<Category | null>(null)
  const [editing, setEditing] = useState<{ id: number | null; form: SaveCategory } | null>(null)
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['categories'] })
  const save = useMutation({ mutationFn: () => catalogApi.saveCategory(editing!.id, editing!.form), onSuccess: () => { setEditing(null); setSelected(null); refresh() } })
  const remove = useConfirmDelete<Category>({ what: 'category', name: (c) => c.name, remove: (c) => catalogApi.deleteCategory(c.id), invalidate: ['categories'],
    onDeleted: () => setSelected(null), note: 'Categories with products or product types can’t be deleted — mark them inactive instead.' })
  const editCategory = (c: Category) => setEditing({ id: c.id, form: { name: c.name, description: c.description, parentId: c.parentId, displayOrder: c.displayOrder, isActive: c.isActive } })

  if (tree.isLoading) return <PageLoading />
  return (
    <>
      <PageHeader title="Product categories" description="Create a category first, then add product types and their attributes. Categories are flat."
        actions={<Button renderIcon={Add} onClick={() => setEditing({ id: null, form: { name: '', parentId: null, displayOrder: 0, isActive: true } })}>Add category</Button>} />
      <div className="tree-layout">
        <SimpleTable rows={tree.data} loading={tree.isLoading} rowKey={(c) => c.id} onRowClick={setSelected}
          columns={[
            { key: 'name', header: 'Category', render: (c) => <><strong>{c.name}</strong>{!c.isActive && <Tag size="sm" type="cool-gray">Inactive</Tag>}{c.description && <div className="cell-sub">{c.description}</div>}</> },
            { key: 'products', header: 'Products', align: 'end', render: (c) => c.productCount },
            { key: 'x', header: '', width: '7rem', render: (c) => <RowActions name={c.name} onEdit={() => editCategory(c)} onDelete={() => remove.ask(c)} /> },
          ]} />
        {remove.modal}
        {selected && (
          <div className="tree-detail">
            <h3>{selected.name}</h3>
            <p className="cell-sub">{selected.productCount} products</p>
            {selected.description && <p>{selected.description}</p>}
            <div className="button-row">
              <Button size="sm" renderIcon={ArrowRight} onClick={() => navigate(`/config/types?categoryId=${selected.id}`)}>Add product type</Button>
              <Button kind="tertiary" size="sm" renderIcon={Edit} onClick={() => editCategory(selected)}>Edit</Button>
              <Button kind="danger--ghost" size="sm" renderIcon={TrashCan} onClick={() => remove.ask(selected)}>Delete</Button>
            </div>
          </div>
        )}
      </div>
      <Modal open={!!editing} modalHeading={editing?.id ? 'Edit category' : 'Add category'} primaryButtonText={editing?.id ? 'Update category' : 'Create category'} secondaryButtonText="Cancel"
        primaryButtonDisabled={!editing?.form.name || save.isPending} onRequestClose={() => setEditing(null)} onRequestSubmit={() => save.mutate()}>
        {editing && (
          <Stack gap={5}>
            {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
            <TextInput id="cn" labelText="Name" value={editing.form.name} onChange={(e) => setEditing({ ...editing, form: { ...editing.form, name: e.target.value } })} />
            <TextInput id="cd" labelText="Description" value={editing.form.description ?? ''} onChange={(e) => setEditing({ ...editing, form: { ...editing.form, description: e.target.value } })} />
            <NumberInput id="co" label="Display order" value={editing.form.displayOrder} onChange={(_e, { value }) => setEditing({ ...editing, form: { ...editing.form, displayOrder: Number(value) || 0 } })} />
            <Checkbox id="ca" labelText="Active" checked={editing.form.isActive} onChange={(_e, { checked }) => setEditing({ ...editing, form: { ...editing.form, isActive: checked } })} />
          </Stack>
        )}
      </Modal>
    </>
  )
}
