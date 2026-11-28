import { useMemo, useState } from 'react'
import { Button, Checkbox, DismissibleTag, InlineNotification, Modal, NumberInput, Search, Select, SelectItem, Stack, TextInput } from '@carbon/react'
import { Add } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { errorMessage } from '../../lib/api'
import { catalogApi, type Vehicle } from '../catalog/api'

interface Props {
  value: number[]
  onChange: (ids: number[]) => void
}

const years = (v: Vehicle) => (v.yearFrom || v.yearTo ? `${v.yearFrom ?? '…'}–${v.yearTo ?? 'now'}` : '')
const detail = (v: Vehicle) => [years(v), v.engineCode, v.fuelType].filter(Boolean).join(' · ')

// Tick every vehicle a part fits (e.g. one oil filter fits Axio, Fit and Vitz); grouped by make, searchable
export function VehiclePicker({ value, onChange }: Props) {
  const vehicles = useQuery({ queryKey: ['vehicles'], queryFn: () => catalogApi.vehicles() })
  const [search, setSearch] = useState('')
  const [adding, setAdding] = useState(false)
  const selected = new Set(value)

  const all = vehicles.data ?? []
  const groups = useMemo(() => {
    const words = search.toLowerCase().split(/\s+/).filter(Boolean)
    const match = (v: Vehicle) => {
      const text = `${v.make} ${v.model} ${v.engineCode ?? ''} ${v.fuelType ?? ''} ${years(v)}`.toLowerCase()
      return words.every((w) => text.includes(w))
    }
    const byMake = new Map<string, Vehicle[]>()
    for (const v of all.filter(match).sort((a, b) => a.make.localeCompare(b.make) || a.model.localeCompare(b.model)))
      byMake.set(v.make, [...(byMake.get(v.make) ?? []), v])
    return [...byMake.entries()]
  }, [all, search])

  const toggle = (id: number, on: boolean) => onChange(on ? [...value, id] : value.filter((x) => x !== id))
  const toggleMake = (list: Vehicle[], on: boolean) => {
    const ids = list.map((v) => v.id)
    onChange(on ? [...new Set([...value, ...ids])] : value.filter((x) => !ids.includes(x)))
  }
  const chosen = all.filter((v) => selected.has(v.id))

  return (
    <div className="vehicle-picker">
      <div className="vehicle-picker__bar">
        <Search id="vehicle-search" size="md" labelText="Search vehicles" placeholder="Search make, model, engine code — e.g. Axio, 1NZ, diesel"
          value={search} onChange={(e) => setSearch(e.target.value)} />
        <Button kind="tertiary" size="md" renderIcon={Add} onClick={() => setAdding(true)}>Add new vehicle</Button>
      </div>

      <div className="vehicle-picker__chosen" aria-live="polite">
        <span>{chosen.length === 0 ? 'No vehicles selected yet' : `Fits ${chosen.length} vehicle${chosen.length === 1 ? '' : 's'}:`}</span>
        {chosen.map((v) => (
          <DismissibleTag key={v.id} type="blue" size="md" text={`${v.make} ${v.model}`} title={`Remove ${v.make} ${v.model}`} onClose={() => toggle(v.id, false)} />
        ))}
        {chosen.length > 1 && <Button kind="ghost" size="sm" onClick={() => onChange([])}>Clear all</Button>}
      </div>

      <div className="vehicle-picker__list">
        {vehicles.isLoading && <p className="form-hint">Loading vehicles…</p>}
        {!vehicles.isLoading && groups.length === 0 && (
          <p className="form-hint">{all.length === 0 ? 'No vehicles yet — add the first one.' : 'No vehicle matches your search.'}</p>
        )}
        {groups.map(([make, list]) => {
          const count = list.filter((v) => selected.has(v.id)).length
          return (
            <fieldset key={make} className="vehicle-picker__group">
              <legend>
                <span>{make}</span>
                <small>{count > 0 ? `${count} of ${list.length} selected` : `${list.length} model${list.length === 1 ? '' : 's'}`}</small>
                {list.length > 1 && (
                  <Button kind="ghost" size="sm" onClick={() => toggleMake(list, count < list.length)}>
                    {count < list.length ? `Select all ${make}` : 'Unselect all'}
                  </Button>
                )}
              </legend>
              <div className="vehicle-picker__options">
                {list.map((v) => (
                  <Checkbox key={v.id} id={`veh-${v.id}`} checked={selected.has(v.id)} onChange={(_e, { checked }) => toggle(v.id, checked)}
                    labelText={<span className="vehicle-picker__label"><strong>{v.model}</strong>{detail(v) && <small>{detail(v)}</small>}</span>} />
                ))}
              </div>
            </fieldset>
          )
        })}
      </div>

      {adding && (
        <AddVehicleModal initialMake={search.trim().split(/\s+/)[0] ?? ''} onClose={() => setAdding(false)}
          onAdded={(v) => { setAdding(false); onChange([...value, v.id]) }} />
      )}
    </div>
  )
}

// Mounted only while open, so it starts fresh each time with the make taken from the search box
function AddVehicleModal({ initialMake, onClose, onAdded }: { initialMake: string; onClose: () => void; onAdded: (v: Vehicle) => void }) {
  const queryClient = useQueryClient()
  const [form, setForm] = useState({ make: initialMake, model: '', yearFrom: null as number | null, yearTo: null as number | null, engineCode: '', fuelType: '' })
  const save = useMutation({
    mutationFn: () => catalogApi.saveVehicle(null, { ...form, make: form.make.trim(), model: form.model.trim(), engineCode: form.engineCode || null, fuelType: form.fuelType || null }),
    onSuccess: (v) => { queryClient.invalidateQueries({ queryKey: ['vehicles'] }); onAdded(v) },
  })
  return (
    <Modal open modalHeading="Add a vehicle" primaryButtonText={save.isPending ? 'Adding…' : 'Add and select'} secondaryButtonText="Cancel"
      primaryButtonDisabled={!form.make.trim() || !form.model.trim() || save.isPending}
      onRequestClose={onClose} onRequestSubmit={() => save.mutate()}>
      <Stack gap={5}>
        {save.error && <InlineNotification kind="error" title="Not added" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
        <div className="inline-row">
          <TextInput id="nv-make" labelText="Make *" placeholder="e.g. Toyota" value={form.make} autoFocus onChange={(e) => setForm({ ...form, make: e.target.value })} />
          <TextInput id="nv-model" labelText="Model *" placeholder="e.g. Vitz KSP130" value={form.model} onChange={(e) => setForm({ ...form, model: e.target.value })} />
        </div>
        <div className="inline-row">
          <NumberInput id="nv-from" label="Year from" allowEmpty hideSteppers value={form.yearFrom ?? ''}
            onChange={(_e, { value }) => setForm({ ...form, yearFrom: value === '' ? null : Number(value) })} />
          <NumberInput id="nv-to" label="Year to" allowEmpty hideSteppers value={form.yearTo ?? ''}
            onChange={(_e, { value }) => setForm({ ...form, yearTo: value === '' ? null : Number(value) })} />
        </div>
        <div className="inline-row">
          <TextInput id="nv-engine" labelText="Engine code" placeholder="e.g. 1KR-FE" value={form.engineCode} onChange={(e) => setForm({ ...form, engineCode: e.target.value })} />
          <Select id="nv-fuel" labelText="Fuel" value={form.fuelType} onChange={(e) => setForm({ ...form, fuelType: e.target.value })}>
            {['', 'Petrol', 'Diesel', 'Hybrid', 'Electric'].map((x) => <SelectItem key={x} value={x} text={x || '—'} />)}
          </Select>
        </div>
      </Stack>
    </Modal>
  )
}
