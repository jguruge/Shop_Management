import { useEffect, useState } from 'react'
import { Button, Checkbox, Column, Grid, InlineNotification, Modal, NumberInput, Select, SelectItem, TextArea, TextInput } from '@carbon/react'
import { Add, TrashCan } from '@carbon/icons-react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useAuth } from '../../auth/context'
import { errorMessage } from '../../lib/api'
import { customersApi, customerTypeLabel, customerTypes, type CustomerDetail, type SaveCustomer } from './api'

interface Props {
  open: boolean
  onClose: () => void
  onSaved: (c: CustomerDetail) => void
  customer?: CustomerDetail | null
  quick?: boolean
  initialName?: string
}

const blank: SaveCustomer = {
  name: '', type: 'Regular', mobile: '', phone2: '', nicOrBrn: '', address: '', city: '', email: '', creditAllowed: false,
  creditLimit: 0, creditPeriodDays: 30, priceLevel: 'Retail', guarantorName: '', guarantorPhone: '', notes: '', status: 'Active', vehicles: [],
}

export function CustomerFormModal({ open, onClose, onSaved, customer, quick, initialName }: Props) {
  const { isManager } = useAuth()
  const queryClient = useQueryClient()
  const [form, setForm] = useState<SaveCustomer>(blank)
  useEffect(() => {
    if (!open) return
    setForm(customer ? { ...customer, vehicles: customer.vehicles } : { ...blank, name: initialName ?? '' })
  }, [open, customer, initialName])

  const set = <K extends keyof SaveCustomer>(k: K, v: SaveCustomer[K]) => setForm((f) => ({ ...f, [k]: v }))
  const save = useMutation({
    mutationFn: () => customersApi.save(customer?.id ?? null, { ...form, email: form.email || null }),
    onSuccess: (c) => {
      queryClient.invalidateQueries({ queryKey: ['customers'] })
      queryClient.setQueryData(['customer', c.id], c)
      onSaved(c)
    },
  })

  return (
    <Modal open={open} size={quick ? 'sm' : 'lg'} modalHeading={customer ? `Edit ${customer.name}` : quick ? 'Quick add customer' : 'Add customer'}
      primaryButtonText={save.isPending ? 'Saving…' : 'Save'} secondaryButtonText="Cancel" primaryButtonDisabled={save.isPending || !form.name || !form.mobile}
      onRequestClose={onClose} onRequestSubmit={() => save.mutate()}>
      {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
      <Grid narrow className="modal-grid">
        <Column sm={4} md={4} lg={8}><TextInput id="c-name" labelText="Name *" value={form.name} onChange={(e) => set('name', e.target.value)} data-modal-primary-focus /></Column>
        <Column sm={4} md={4} lg={8}><TextInput id="c-mobile" labelText="Mobile *" placeholder="07X XXX XXXX" value={form.mobile} onChange={(e) => set('mobile', e.target.value)} /></Column>
        {!quick && <>
          <Column sm={4} md={4} lg={8}>
            <Select id="c-type" labelText="Customer type" value={form.type} onChange={(e) => set('type', e.target.value as SaveCustomer['type'])}>
              {customerTypes.map((t) => <SelectItem key={t} value={t} text={customerTypeLabel[t]} />)}
            </Select>
          </Column>
          <Column sm={4} md={4} lg={8}><TextInput id="c-nic" labelText="NIC / Business reg. no." helperText="Required for credit" value={form.nicOrBrn ?? ''} onChange={(e) => set('nicOrBrn', e.target.value)} /></Column>
          <Column sm={4} md={4} lg={8}><TextInput id="c-phone2" labelText="Other phone" value={form.phone2 ?? ''} onChange={(e) => set('phone2', e.target.value)} /></Column>
          <Column sm={4} md={4} lg={8}><TextInput id="c-email" labelText="Email" value={form.email ?? ''} onChange={(e) => set('email', e.target.value)} /></Column>
          <Column sm={4} md={6} lg={11}><TextInput id="c-address" labelText="Address" value={form.address ?? ''} onChange={(e) => set('address', e.target.value)} /></Column>
          <Column sm={4} md={2} lg={5}><TextInput id="c-city" labelText="City" value={form.city ?? ''} onChange={(e) => set('city', e.target.value)} /></Column>
          <Column sm={4} md={8} lg={16}><h4 className="modal-section">Credit {!isManager && <small>(set by a Manager)</small>}</h4></Column>
          <Column sm={4} md={2} lg={4}>
            <Checkbox id="c-credit" labelText="Allow credit" disabled={!isManager} checked={form.creditAllowed} onChange={(_e, { checked }) => set('creditAllowed', checked)} />
          </Column>
          <Column sm={4} md={2} lg={4}>
            <NumberInput id="c-limit" label="Credit limit (LKR)" hideSteppers min={0} disabled={!isManager || !form.creditAllowed} value={form.creditLimit}
              onChange={(_e, { value }) => set('creditLimit', Number(value) || 0)} />
          </Column>
          <Column sm={4} md={2} lg={4}>
            <NumberInput id="c-period" label="Credit period (days)" hideSteppers min={1} disabled={!isManager || !form.creditAllowed} value={form.creditPeriodDays ?? 30}
              onChange={(_e, { value }) => set('creditPeriodDays', Number(value) || 30)} />
          </Column>
          <Column sm={4} md={2} lg={4}>
            <Select id="c-price" labelText="Price level" value={form.priceLevel} onChange={(e) => set('priceLevel', e.target.value as 'Retail' | 'Garage')}>
              <SelectItem value="Retail" text="Retail" /><SelectItem value="Garage" text="Garage / wholesale" />
            </Select>
          </Column>
          <Column sm={4} md={4} lg={6}><TextInput id="c-gname" labelText="Guarantor name" value={form.guarantorName ?? ''} onChange={(e) => set('guarantorName', e.target.value)} /></Column>
          <Column sm={4} md={4} lg={5}><TextInput id="c-gphone" labelText="Guarantor phone" value={form.guarantorPhone ?? ''} onChange={(e) => set('guarantorPhone', e.target.value)} /></Column>
          <Column sm={4} md={4} lg={5}>
            <Select id="c-status" labelText="Status" disabled={!isManager} value={form.status} onChange={(e) => set('status', e.target.value as 'Active' | 'Blocked')}>
              <SelectItem value="Active" text="Active" /><SelectItem value="Blocked" text="Blocked" />
            </Select>
          </Column>
          <Column sm={4} md={8} lg={16}><h4 className="modal-section">Vehicles</h4></Column>
          {form.vehicles.map((v, i) => (
            <Column sm={4} md={8} lg={16} key={i}>
              <div className="inline-row">
                <TextInput id={`v-no-${i}`} labelText="Vehicle no." placeholder="WP CAB-1234" value={v.vehicleNo} onChange={(e) => set('vehicles', form.vehicles.map((x, j) => (j === i ? { ...x, vehicleNo: e.target.value } : x)))} />
                <TextInput id={`v-make-${i}`} labelText="Make" value={v.make ?? ''} onChange={(e) => set('vehicles', form.vehicles.map((x, j) => (j === i ? { ...x, make: e.target.value } : x)))} />
                <TextInput id={`v-model-${i}`} labelText="Model" value={v.model ?? ''} onChange={(e) => set('vehicles', form.vehicles.map((x, j) => (j === i ? { ...x, model: e.target.value } : x)))} />
                <Button kind="ghost" hasIconOnly renderIcon={TrashCan} iconDescription="Remove" onClick={() => set('vehicles', form.vehicles.filter((_, j) => j !== i))} />
              </div>
            </Column>
          ))}
          <Column sm={4} md={8} lg={16}>
            <Button kind="ghost" size="sm" renderIcon={Add} onClick={() => set('vehicles', [...form.vehicles, { vehicleNo: '' }])}>Add vehicle</Button>
          </Column>
          <Column sm={4} md={8} lg={16}><TextArea id="c-notes" labelText="Notes" rows={2} value={form.notes ?? ''} onChange={(e) => set('notes', e.target.value)} /></Column>
        </>}
      </Grid>
    </Modal>
  )
}
