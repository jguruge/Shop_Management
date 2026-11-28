import { useState } from 'react'
import { Button, Checkbox, InlineNotification, Modal, NumberInput, Select, SelectItem, Stack, Tag, TextInput } from '@carbon/react'
import { Add } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { PageHeader } from '../../components/PageHeader'
import { RowActions } from '../../components/RowActions'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { SimpleTable } from '../../components/SimpleTable'
import { errorMessage } from '../../lib/api'
import { catalogApi, type Brand, type BrandKind, type Unit, type Vehicle } from './api'

function useSave<T>(key: string, fn: (id: number | null, body: T) => Promise<unknown>, onDone: () => void) {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: ({ id, body }: { id: number | null; body: T }) => fn(id, body), onSuccess: () => { queryClient.invalidateQueries({ queryKey: [key] }); onDone() } })
}

export function BrandsPage() {
  const brands = useQuery({ queryKey: ['brands'], queryFn: catalogApi.brands })
  const [edit, setEdit] = useState<{ id: number | null; body: Omit<Brand, 'id'> } | null>(null)
  const save = useSave('brands', catalogApi.saveBrand, () => setEdit(null))
  const remove = useConfirmDelete<Brand>({ what: 'brand', name: (b) => b.name, remove: (b) => catalogApi.deleteBrand(b.id), invalidate: ['brands'],
    note: 'Brands used by products can’t be deleted — mark them inactive instead.' })
  return (
    <>
      <PageHeader title="Brands" actions={<Button renderIcon={Add} onClick={() => setEdit({ id: null, body: { name: '', kind: 'Aftermarket', country: '', isActive: true } })}>Add brand</Button>} />
      <SimpleTable rows={brands.data} loading={brands.isLoading} rowKey={(b) => b.id} onRowClick={(b) => setEdit({ id: b.id, body: { ...b } })}
        columns={[
          { key: 'n', header: 'Brand', render: (b) => <>{b.name} {!b.isActive && <Tag size="sm" type="cool-gray">Inactive</Tag>}</> },
          { key: 'k', header: 'Kind', render: (b) => b.kind },
          { key: 'c', header: 'Country', render: (b) => b.country ?? '—' },
          { key: 'x', header: '', width: '7rem', render: (b) => <RowActions name={b.name} onEdit={() => setEdit({ id: b.id, body: { ...b } })} onDelete={() => remove.ask(b)} /> },
        ]} />
      {remove.modal}
      <Modal open={!!edit} modalHeading={edit?.id ? 'Edit brand' : 'Add brand'} primaryButtonText="Save" secondaryButtonText="Cancel" primaryButtonDisabled={!edit?.body.name}
        onRequestClose={() => setEdit(null)} onRequestSubmit={() => edit && save.mutate(edit)}>
        {edit && <Stack gap={5}>
          {save.error && <InlineNotification kind="error" title={errorMessage(save.error)} lowContrast hideCloseButton />}
          <TextInput id="bn" labelText="Name" value={edit.body.name} onChange={(e) => setEdit({ ...edit, body: { ...edit.body, name: e.target.value } })} />
          <Select id="bk" labelText="Kind" value={edit.body.kind} onChange={(e) => setEdit({ ...edit, body: { ...edit.body, kind: e.target.value as BrandKind } })}>
            {['Genuine', 'Aftermarket', 'Lubricant', 'Other'].map((k) => <SelectItem key={k} value={k} text={k} />)}
          </Select>
          <TextInput id="bc" labelText="Country" value={edit.body.country ?? ''} onChange={(e) => setEdit({ ...edit, body: { ...edit.body, country: e.target.value } })} />
          <Checkbox id="ba" labelText="Active" checked={edit.body.isActive} onChange={(_e, { checked }) => setEdit({ ...edit, body: { ...edit.body, isActive: checked } })} />
        </Stack>}
      </Modal>
    </>
  )
}

export function UnitsPage() {
  const units = useQuery({ queryKey: ['units'], queryFn: catalogApi.units })
  const [edit, setEdit] = useState<{ id: number | null; body: Omit<Unit, 'id'> } | null>(null)
  const save = useSave('units', catalogApi.saveUnit, () => setEdit(null))
  const remove = useConfirmDelete<Unit>({ what: 'unit', name: (u) => `${u.name} (${u.symbol})`, remove: (u) => catalogApi.deleteUnit(u.id), invalidate: ['units'] })
  return (
    <>
      <PageHeader title="Units of measure" actions={<Button renderIcon={Add} onClick={() => setEdit({ id: null, body: { name: '', symbol: '', allowsDecimal: false } })}>Add unit</Button>} />
      <SimpleTable rows={units.data} loading={units.isLoading} rowKey={(u) => u.id} onRowClick={(u) => setEdit({ id: u.id, body: { ...u } })}
        columns={[
          { key: 'n', header: 'Unit', render: (u) => u.name },
          { key: 's', header: 'Symbol', render: (u) => u.symbol },
          { key: 'd', header: 'Fractions', render: (u) => (u.allowsDecimal ? 'Yes (e.g. 1.5 L)' : 'Whole units') },
          { key: 'x', header: '', width: '7rem', render: (u) => <RowActions name={u.name} onEdit={() => setEdit({ id: u.id, body: { ...u } })} onDelete={() => remove.ask(u)} /> },
        ]} />
      {remove.modal}
      <Modal open={!!edit} modalHeading={edit?.id ? 'Edit unit' : 'Add unit'} primaryButtonText="Save" secondaryButtonText="Cancel" primaryButtonDisabled={!edit?.body.name || !edit.body.symbol}
        onRequestClose={() => setEdit(null)} onRequestSubmit={() => edit && save.mutate(edit)}>
        {edit && <Stack gap={5}>
          {save.error && <InlineNotification kind="error" title={errorMessage(save.error)} lowContrast hideCloseButton />}
          <TextInput id="un" labelText="Name" value={edit.body.name} onChange={(e) => setEdit({ ...edit, body: { ...edit.body, name: e.target.value } })} />
          <TextInput id="us" labelText="Symbol" value={edit.body.symbol} onChange={(e) => setEdit({ ...edit, body: { ...edit.body, symbol: e.target.value } })} />
          <Checkbox id="ud" labelText="Can be sold in fractions" checked={edit.body.allowsDecimal} onChange={(_e, { checked }) => setEdit({ ...edit, body: { ...edit.body, allowsDecimal: checked } })} />
        </Stack>}
      </Modal>
    </>
  )
}

export function VehiclesPage() {
  const [search, setSearch] = useState('')
  const vehicles = useQuery({ queryKey: ['vehicles', search], queryFn: () => catalogApi.vehicles(search) })
  const [edit, setEdit] = useState<{ id: number | null; body: Omit<Vehicle, 'id' | 'label'> } | null>(null)
  const save = useSave('vehicles', catalogApi.saveVehicle, () => setEdit(null))
  const remove = useConfirmDelete<Vehicle>({ what: 'vehicle', name: (v) => v.label, remove: (v) => catalogApi.deleteVehicle(v.id), invalidate: ['vehicles'] })
  const b = edit?.body
  return (
    <>
      <PageHeader title="Vehicle catalogue" description="Makes and models used for spare part compatibility"
        actions={<Button renderIcon={Add} onClick={() => setEdit({ id: null, body: { make: '', model: '', yearFrom: null, yearTo: null, engineCode: '', fuelType: '' } })}>Add vehicle</Button>} />
      <SimpleTable rows={vehicles.data} loading={vehicles.isLoading} rowKey={(v) => v.id} onRowClick={(v) => setEdit({ id: v.id, body: { ...v } })} search={{ value: search, onChange: setSearch }}
        columns={[
          { key: 'm', header: 'Vehicle', render: (v) => v.label },
          { key: 'f', header: 'Fuel', render: (v) => v.fuelType ?? '—' },
          { key: 'x', header: '', width: '7rem', render: (v) => <RowActions name={v.label} onEdit={() => setEdit({ id: v.id, body: { ...v } })} onDelete={() => remove.ask(v)} /> },
        ]} />
      {remove.modal}
      <Modal open={!!edit} modalHeading={edit?.id ? 'Edit vehicle' : 'Add vehicle'} primaryButtonText="Save" secondaryButtonText="Cancel" primaryButtonDisabled={!b?.make || !b.model}
        onRequestClose={() => setEdit(null)} onRequestSubmit={() => edit && save.mutate(edit)}>
        {edit && b && <Stack gap={5}>
          {save.error && <InlineNotification kind="error" title={errorMessage(save.error)} lowContrast hideCloseButton />}
          <div className="inline-row">
            <TextInput id="vm" labelText="Make" value={b.make} onChange={(e) => setEdit({ ...edit, body: { ...b, make: e.target.value } })} />
            <TextInput id="vmo" labelText="Model" value={b.model} onChange={(e) => setEdit({ ...edit, body: { ...b, model: e.target.value } })} />
          </div>
          <div className="inline-row">
            <NumberInput id="vf" label="Year from" allowEmpty hideSteppers value={b.yearFrom ?? ''} onChange={(_e, { value }) => setEdit({ ...edit, body: { ...b, yearFrom: value === '' ? null : Number(value) } })} />
            <NumberInput id="vt" label="Year to" allowEmpty hideSteppers value={b.yearTo ?? ''} onChange={(_e, { value }) => setEdit({ ...edit, body: { ...b, yearTo: value === '' ? null : Number(value) } })} />
          </div>
          <div className="inline-row">
            <TextInput id="ve" labelText="Engine code" value={b.engineCode ?? ''} onChange={(e) => setEdit({ ...edit, body: { ...b, engineCode: e.target.value } })} />
            <Select id="vfu" labelText="Fuel" value={b.fuelType ?? ''} onChange={(e) => setEdit({ ...edit, body: { ...b, fuelType: e.target.value } })}>
              {['', 'Petrol', 'Diesel', 'Hybrid', 'Electric'].map((x) => <SelectItem key={x} value={x} text={x || '—'} />)}
            </Select>
          </div>
        </Stack>}
      </Modal>
    </>
  )
}
