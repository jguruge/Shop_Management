import { useState } from 'react'
import { Button, Checkbox, InlineNotification, Modal, NumberInput, Select, SelectItem, Stack, Tag, TextArea, TextInput } from '@carbon/react'
import { Add, ArrowDown, ArrowUp, Copy, Edit, TrashCan } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useParams } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { ErrorNotice, PageLoading } from '../../components/States'
import { errorMessage } from '../../lib/api'
import { ProductTypeModal } from './ProductTypesPage'
import { attributeDataTypes, catalogApi, type Attribute, type SaveAttribute } from './api'

const blank: SaveAttribute = {
  name: '', code: '', dataType: 'Text', unit: '', options: [], isRequired: false, isSearchable: false, showOnQr: true, showOnLabel: false,
  minValue: null, maxValue: null, pattern: null, isActive: true,
}

export default function ProductTypeDetailPage() {
  const id = Number(useParams().id)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const type = useQuery({ queryKey: ['productType', id], queryFn: () => catalogApi.type(id) })
  const [editingType, setEditingType] = useState(false)
  const [confirmDeleteType, setConfirmDeleteType] = useState(false)
  const [attr, setAttr] = useState<{ id: number | null; form: SaveAttribute; optionsText: string } | null>(null)
  const refresh = () => { queryClient.invalidateQueries({ queryKey: ['productType', id] }); queryClient.invalidateQueries({ queryKey: ['productTypes'] }) }

  const saveAttr = useMutation({
    mutationFn: () => catalogApi.saveAttribute(id, attr!.id, { ...attr!.form, options: attr!.optionsText.split(/[\n,]/).map((o) => o.trim()).filter(Boolean) }),
    onSuccess: () => { setAttr(null); refresh() },
  })
  const removeAttr = useMutation({ mutationFn: (attributeId: number) => catalogApi.deleteAttribute(id, attributeId), onSuccess: refresh })
  const reorder = useMutation({ mutationFn: (ids: number[]) => catalogApi.reorderAttributes(id, ids), onSuccess: refresh })
  const clone = useMutation({ mutationFn: () => catalogApi.cloneType(id), onSuccess: (t) => navigate(`/config/types/${t.id}`) })
  const deleteType = useMutation({ mutationFn: () => catalogApi.deleteType(id), onSuccess: () => { queryClient.invalidateQueries({ queryKey: ['productTypes'] }); navigate('/config/types') } })

  if (type.isLoading) return <PageLoading />
  if (type.error || !type.data) return <ErrorNotice error={type.error} />
  const t = type.data
  const attrs = [...t.attributes].sort((a, b) => a.displayOrder - b.displayOrder)
  const move = (index: number, delta: number) => {
    const ids = attrs.map((a) => a.id)
    const [item] = ids.splice(index, 1)
    ids.splice(index + delta, 0, item)
    reorder.mutate(ids)
  }
  const edit = (a: Attribute) => setAttr({ id: a.id, form: { ...a }, optionsText: a.options.join('\n') })
  const f = attr?.form

  return (
    <>
      <PageHeader title={t.name} crumbs={[{ label: 'Product types', to: '/config/types' }]} description={`${t.categoryName} · ${t.productCount} products`}
        actions={<>
          <Button kind="tertiary" renderIcon={Copy} onClick={() => clone.mutate()}>Copy type</Button>
          <Button kind="tertiary" renderIcon={Edit} onClick={() => setEditingType(true)}>Edit type</Button>
          <Button kind="danger--tertiary" renderIcon={TrashCan} onClick={() => setConfirmDeleteType(true)}>Delete type</Button>
          <Button renderIcon={Add} onClick={() => setAttr({ id: null, form: blank, optionsText: '' })}>Add attribute</Button>
        </>} />
      {deleteType.error && <InlineNotification kind="error" title="Type not deleted" subtitle={errorMessage(deleteType.error)} lowContrast hideCloseButton />}
      <SimpleTable rows={attrs} rowKey={(a) => a.id} emptyText="No attributes yet. Add the details every product of this type needs."
        columns={[
          { key: 'o', header: '', width: '6rem', render: (a) => { const i = attrs.indexOf(a); return <>
            <Button kind="ghost" size="sm" hasIconOnly renderIcon={ArrowUp} iconDescription="Move up" disabled={i === 0} onClick={() => move(i, -1)} />
            <Button kind="ghost" size="sm" hasIconOnly renderIcon={ArrowDown} iconDescription="Move down" disabled={i === attrs.length - 1} onClick={() => move(i, 1)} />
          </> } },
          { key: 'n', header: 'Attribute', render: (a) => <><strong>{a.name}</strong>{a.unit && ` (${a.unit})`}{!a.isActive && <Tag size="sm" type="cool-gray">Inactive</Tag>}<div className="cell-sub">{a.code}</div></> },
          { key: 't', header: 'Type', render: (a) => a.dataType },
          { key: 'opt', header: 'Options', render: (a) => <span className="cell-sub">{a.options.join(', ')}</span> },
          { key: 'f', header: 'Flags', render: (a) => <>{a.isRequired && <Tag size="sm" type="red">Required</Tag>}{a.isSearchable && <Tag size="sm" type="blue">Search</Tag>}{a.showOnQr && <Tag size="sm">QR</Tag>}{a.showOnLabel && <Tag size="sm" type="purple">Label</Tag>}</> },
          { key: 'x', header: '', render: (a) => <>
            <Button kind="ghost" size="sm" hasIconOnly renderIcon={Edit} iconDescription="Edit" onClick={() => edit(a)} />
            <Button kind="ghost" size="sm" hasIconOnly renderIcon={TrashCan} iconDescription="Remove (deactivates if in use)" onClick={() => removeAttr.mutate(a.id)} />
          </> },
        ]} />
      {removeAttr.error && <InlineNotification kind="error" title="Attribute not deleted" subtitle={errorMessage(removeAttr.error)} lowContrast hideCloseButton />}

      {editingType && <ProductTypeModal open id={id} initial={{ name: t.name, description: t.description, categoryId: t.categoryId, tracksExpiry: t.tracksExpiry, hasWarranty: t.hasWarranty, hasVehicleCompatibility: t.hasVehicleCompatibility, isActive: t.isActive }}
        onClose={() => setEditingType(false)} onSaved={() => { setEditingType(false); refresh() }} />}

      <Modal open={confirmDeleteType} danger modalHeading="Delete product type?" primaryButtonText="Delete" secondaryButtonText="Cancel"
        primaryButtonDisabled={deleteType.isPending} onRequestClose={() => setConfirmDeleteType(false)} onRequestSubmit={() => deleteType.mutate()}>
        <p>This permanently removes the type and its attributes. Types used by products cannot be deleted.</p>
      </Modal>

      <Modal open={!!attr} modalHeading={attr?.id ? 'Edit attribute' : 'Add attribute'} primaryButtonText={attr?.id ? 'Update attribute' : 'Create attribute'} secondaryButtonText="Cancel"
        primaryButtonDisabled={!f?.name || saveAttr.isPending} onRequestClose={() => setAttr(null)} onRequestSubmit={() => saveAttr.mutate()}>
        {attr && f && (
          <Stack gap={5}>
            {saveAttr.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(saveAttr.error)} lowContrast hideCloseButton />}
            <div className="inline-row">
              <TextInput id="an" labelText="Name" placeholder="e.g. Viscosity grade" value={f.name} onChange={(e) => setAttr({ ...attr, form: { ...f, name: e.target.value } })} />
              <TextInput id="au" labelText="Unit" placeholder="L, mm, Ah" value={f.unit ?? ''} onChange={(e) => setAttr({ ...attr, form: { ...f, unit: e.target.value } })} />
            </div>
            <Select id="at" labelText="Data type" value={f.dataType} onChange={(e) => setAttr({ ...attr, form: { ...f, dataType: e.target.value as SaveAttribute['dataType'] } })}>
              {attributeDataTypes.map((d) => <SelectItem key={d} value={d} text={d} />)}
            </Select>
            {(f.dataType === 'Select' || f.dataType === 'MultiSelect') && (
              <TextArea id="ao" labelText="Options (one per line)" rows={4} value={attr.optionsText} onChange={(e) => setAttr({ ...attr, optionsText: e.target.value })} />
            )}
            {(f.dataType === 'Number' || f.dataType === 'Decimal') && (
              <div className="inline-row">
                <NumberInput id="amin" label="Minimum" allowEmpty hideSteppers value={f.minValue ?? ''} onChange={(_e, { value }) => setAttr({ ...attr, form: { ...f, minValue: value === '' ? null : Number(value) } })} />
                <NumberInput id="amax" label="Maximum" allowEmpty hideSteppers value={f.maxValue ?? ''} onChange={(_e, { value }) => setAttr({ ...attr, form: { ...f, maxValue: value === '' ? null : Number(value) } })} />
              </div>
            )}
            {f.dataType === 'Text' && <TextInput id="ap" labelText="Validation pattern (regex, optional)" value={f.pattern ?? ''} onChange={(e) => setAttr({ ...attr, form: { ...f, pattern: e.target.value || null } })} />}
            <Checkbox id="ar" labelText="Required" checked={f.isRequired} onChange={(_e, { checked }) => setAttr({ ...attr, form: { ...f, isRequired: checked } })} />
            <Checkbox id="as" labelText="Searchable / filterable" checked={f.isSearchable} onChange={(_e, { checked }) => setAttr({ ...attr, form: { ...f, isSearchable: checked } })} />
            <Checkbox id="aq" labelText="Show on QR scan page" checked={f.showOnQr} onChange={(_e, { checked }) => setAttr({ ...attr, form: { ...f, showOnQr: checked } })} />
            <Checkbox id="al" labelText="Print on label" checked={f.showOnLabel} onChange={(_e, { checked }) => setAttr({ ...attr, form: { ...f, showOnLabel: checked } })} />
            <Checkbox id="aa" labelText="Active" checked={f.isActive} onChange={(_e, { checked }) => setAttr({ ...attr, form: { ...f, isActive: checked } })} />
          </Stack>
        )}
      </Modal>
    </>
  )
}
