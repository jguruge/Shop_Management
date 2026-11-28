import { useEffect, useState } from 'react'
import { Button, Column, Grid, InlineNotification, Modal, NumberInput, Select, SelectItem, TextArea, TextInput } from '@carbon/react'
import { Add } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { RowActions } from '../../components/RowActions'
import { SimpleTable } from '../../components/SimpleTable'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { useDebounced } from '../../components/useDebounced'
import { errorMessage } from '../../lib/api'
import { formatAmount, formatDate } from '../../lib/format'
import { purchasingApi, type SaveSupplier, type Supplier } from './api'

export const blankSupplier: SaveSupplier = {
  name: '', contactPerson: '', phone: '', phone2: '', email: '', address: '', vatNo: '', paymentTermsDays: 30, bankDetails: '',
  ourCustomerCode: '', invoiceDateFormat: 'dd/MM/yyyy', chequePayeeName: '', notes: '', isActive: true,
}

export function SupplierModal({ open, supplier, initial, onClose, onSaved }: { open: boolean; supplier?: Supplier | null; initial?: Partial<SaveSupplier>; onClose: () => void; onSaved: (s: Supplier) => void }) {
  const queryClient = useQueryClient()
  const [form, setForm] = useState<SaveSupplier>(blankSupplier)
  useEffect(() => { if (open) setForm(supplier ? { ...supplier } : { ...blankSupplier, ...initial }) }, [open, supplier, initial])
  const set = <K extends keyof SaveSupplier>(k: K, v: SaveSupplier[K]) => setForm((f) => ({ ...f, [k]: v }))
  const save = useMutation({
    mutationFn: () => purchasingApi.saveSupplier(supplier?.id ?? null, form),
    onSuccess: (s) => { queryClient.invalidateQueries({ queryKey: ['suppliers'] }); onSaved(s) },
  })
  const field = (k: keyof SaveSupplier, label: string, lg = 8, helper?: string) => (
    <Column sm={4} md={4} lg={lg}><TextInput id={`s-${k}`} labelText={label} helperText={helper} value={String(form[k] ?? '')} onChange={(e) => set(k, e.target.value as never)} /></Column>
  )
  return (
    <Modal open={open} size="lg" modalHeading={supplier ? `Edit ${supplier.name}` : 'Add supplier'} primaryButtonText={save.isPending ? 'Saving…' : 'Save'}
      secondaryButtonText="Cancel" primaryButtonDisabled={!form.name || save.isPending} onRequestClose={onClose} onRequestSubmit={() => save.mutate()}>
      {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
      <Grid narrow className="modal-grid">
        {field('name', 'Name *', 8)}{field('contactPerson', 'Contact person', 8)}
        {field('phone', 'Phone', 5)}{field('phone2', 'Other phone', 5)}{field('email', 'Email', 6)}
        {field('address', 'Address', 16)}
        {field('vatNo', 'VAT / TIN', 5)}
        <Column sm={4} md={4} lg={5}><NumberInput id="terms" label="Payment terms (days)" min={0} hideSteppers value={form.paymentTermsDays} onChange={(_e, { value }) => set('paymentTermsDays', Number(value) || 0)} /></Column>
        <Column sm={4} md={4} lg={6}>
          <Select id="fmt" labelText="Invoice date format" helperText="How dates are printed on their invoices" value={form.invoiceDateFormat} onChange={(e) => set('invoiceDateFormat', e.target.value)}>
            {['dd/MM/yyyy', 'MM/dd/yyyy', 'yyyy-MM-dd', 'dd-MM-yyyy', 'dd.MM.yyyy'].map((f) => <SelectItem key={f} value={f} text={f} />)}
          </Select>
        </Column>
        {field('ourCustomerCode', 'Our customer code at supplier', 8, 'e.g. PAN0000000027')}{field('chequePayeeName', 'Cheques payable to', 8)}
        <Column sm={4} md={8} lg={16}><TextArea id="bank" labelText="Bank details" rows={2} value={form.bankDetails ?? ''} onChange={(e) => set('bankDetails', e.target.value)} /></Column>
        <Column sm={4} md={8} lg={16}><TextArea id="snotes" labelText="Notes" rows={2} value={form.notes ?? ''} onChange={(e) => set('notes', e.target.value)} /></Column>
      </Grid>
    </Modal>
  )
}

export default function SuppliersPage() {
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [adding, setAdding] = useState(false)
  const [editing, setEditing] = useState<Supplier | null>(null)
  const remove = useConfirmDelete<Supplier>({ what: 'supplier', name: (s) => s.name, remove: (s) => purchasingApi.deleteSupplier(s.id), invalidate: ['suppliers'],
    note: 'Suppliers with invoices, payments or products can’t be deleted — mark them inactive instead.' })
  const debounced = useDebounced(search)
  const suppliers = useQuery({ queryKey: ['suppliers', debounced], queryFn: () => purchasingApi.suppliers(debounced) })
  return (
    <>
      <PageHeader title="Suppliers" actions={<Button renderIcon={Add} onClick={() => setAdding(true)}>Add supplier</Button>} />
      <SimpleTable rows={suppliers.data} loading={suppliers.isLoading} rowKey={(s) => s.id} onRowClick={(s) => navigate(`/purchasing/suppliers/${s.id}`)}
        search={{ value: search, onChange: setSearch }}
        columns={[
          { key: 'n', header: 'Supplier', render: (s) => <><strong>{s.name}</strong><div className="cell-sub">{s.contactPerson}</div></> },
          { key: 'p', header: 'Phone', render: (s) => s.phone ?? '—' },
          { key: 't', header: 'Terms', render: (s) => (s.paymentTermsDays ? `${s.paymentTermsDays} days` : 'Cash') },
          { key: 'pur', header: 'Purchased', align: 'end', render: (s) => formatAmount(s.totalPurchased) },
          { key: 'b', header: 'We owe', align: 'end', render: (s) => (s.balance > 0 ? <span className="text-negative">{formatAmount(s.balance)}</span> : '—') },
          { key: 'l', header: 'Last purchase', render: (s) => formatDate(s.lastPurchaseDate) },
          { key: 'x', header: '', width: '7rem', render: (s) => <RowActions name={s.name} onEdit={() => setEditing(s)} onDelete={() => remove.ask(s)} /> },
        ]} />
      {remove.modal}
      <SupplierModal open={!!editing} supplier={editing} onClose={() => setEditing(null)} onSaved={() => setEditing(null)} />
      <SupplierModal open={adding} onClose={() => setAdding(false)} onSaved={(s) => { setAdding(false); navigate(`/purchasing/suppliers/${s.id}`) }} />
    </>
  )
}
