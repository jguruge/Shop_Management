import { useState } from 'react'
import { Button, DatePicker, DatePickerInput, InlineNotification, Modal, NumberInput, Select, SelectItem, Stack, TextInput } from '@carbon/react'
import { Edit, Money, TrashCan } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useParams } from 'react-router-dom'
import { KpiTile } from '../../components/Kpi'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { StatusTag } from '../../components/StatusTag'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { ErrorNotice, PageLoading } from '../../components/States'
import { errorMessage } from '../../lib/api'
import { formatAmount, formatDate, splitWords } from '../../lib/format'
import { paymentMethods, type PaymentMethod } from '../../lib/types'
import { SupplierModal } from './SuppliersPage'
import { purchasingApi } from './api'

export default function SupplierDetailPage() {
  const id = Number(useParams().id)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [editing, setEditing] = useState(false)
  const [paying, setPaying] = useState(false)
  const remove = useConfirmDelete<{ id: number; name: string }>({ what: 'supplier', name: (x) => x.name, remove: (x) => purchasingApi.deleteSupplier(x.id),
    invalidate: ['suppliers'], onDeleted: () => navigate('/purchasing/suppliers'),
    note: 'Suppliers with invoices, payments or products can’t be deleted — mark them inactive instead.' })
  const [pay, setPay] = useState({ amount: 0, method: 'Cheque' as PaymentMethod, chequeNo: '', chequeDate: '', reference: '' })
  const supplier = useQuery({ queryKey: ['supplier', id], queryFn: () => purchasingApi.supplier(id) })
  const invoices = useQuery({ queryKey: ['purchaseInvoices', { supplierId: id }], queryFn: () => purchasingApi.invoices({ supplierId: id, pageSize: 100 }) })
  const payments = useQuery({ queryKey: ['supplierPayments', id], queryFn: () => purchasingApi.supplierPayments(id) })
  const record = useMutation({
    mutationFn: () => purchasingApi.paySupplier(id, { amount: pay.amount, method: pay.method, chequeNo: pay.chequeNo || undefined, chequeDate: pay.chequeDate || undefined, reference: pay.reference || undefined }),
    onSuccess: () => { setPaying(false); ['supplier', 'supplierPayments', 'purchaseInvoices'].forEach((k) => queryClient.invalidateQueries({ queryKey: [k] })) },
  })

  if (supplier.isLoading) return <PageLoading />
  if (supplier.error || !supplier.data) return <ErrorNotice error={supplier.error} />
  const s = supplier.data
  return (
    <>
      <PageHeader title={s.name} crumbs={[{ label: 'Suppliers', to: '/purchasing/suppliers' }]}
        description={[s.phone, s.email, s.address].filter(Boolean).join(' · ')}
        actions={<>
          <Button kind="tertiary" renderIcon={Edit} onClick={() => setEditing(true)}>Edit</Button>
          <Button kind="danger--tertiary" renderIcon={TrashCan} onClick={() => remove.ask({ id: s.id, name: s.name })}>Delete</Button>
          <Button renderIcon={Money} disabled={s.balance <= 0} onClick={() => { setPay((p) => ({ ...p, amount: s.balance })); setPaying(true) }}>Record payment</Button>
        </>} />
      {remove.modal}
      <div className="kpi-grid">
        <KpiTile label="Total purchased" value={s.totalPurchased} />
        <KpiTile label="We owe" value={s.balance} tone={s.balance > 0 ? 'warning' : 'default'} />
      </div>
      <p className="form-hint">Date format {s.invoiceDateFormat} · terms {s.paymentTermsDays ? `${s.paymentTermsDays} days` : 'cash'}{s.ourCustomerCode && ` · our code ${s.ourCustomerCode}`}{s.chequePayeeName && ` · cheques to ${s.chequePayeeName}`}</p>
      <Stack gap={6}>
        <SimpleTable title="Invoices" rows={invoices.data?.items} loading={invoices.isLoading} rowKey={(i) => i.id} onRowClick={(i) => navigate(`/purchasing/invoices/${i.id}`)}
          columns={[
            { key: 'no', header: 'Invoice', render: (i) => i.supplierInvoiceNo },
            { key: 'd', header: 'Date', render: (i) => formatDate(i.invoiceDate) },
            { key: 'due', header: 'Due', render: (i) => formatDate(i.dueDate) },
            { key: 't', header: 'Total', align: 'end', render: (i) => formatAmount(i.grandTotal) },
            { key: 'b', header: 'Balance', align: 'end', render: (i) => (i.balance ? formatAmount(i.balance) : '—') },
            { key: 's', header: 'Status', render: (i) => <StatusTag status={i.status} /> },
          ]} />
        <SimpleTable title="Payments" rows={payments.data} rowKey={(p) => p.id} emptyText="No payments yet."
          columns={[
            { key: 'd', header: 'Date', render: (p) => formatDate(p.paymentDate) },
            { key: 'm', header: 'Method', render: (p) => splitWords(p.method) + (p.chequeNo ? ` #${p.chequeNo}` : '') },
            { key: 'a', header: 'Amount', align: 'end', render: (p) => formatAmount(p.amount) },
            { key: 'r', header: 'Reference', render: (p) => p.reference ?? '—' },
          ]} />
      </Stack>
      <SupplierModal open={editing} supplier={s} onClose={() => setEditing(false)} onSaved={() => { setEditing(false); queryClient.invalidateQueries({ queryKey: ['supplier', id] }) }} />
      <Modal open={paying} modalHeading={`Pay ${s.name}`} primaryButtonText="Record payment" secondaryButtonText="Cancel"
        primaryButtonDisabled={pay.amount <= 0 || (pay.method === 'Cheque' && !pay.chequeNo) || record.isPending} onRequestClose={() => setPaying(false)} onRequestSubmit={() => record.mutate()}>
        <Stack gap={5}>
          {record.error && <InlineNotification kind="error" title="Not recorded" subtitle={errorMessage(record.error)} lowContrast hideCloseButton />}
          <p className="form-hint">Applied to the oldest unpaid invoices first.</p>
          <NumberInput id="amt" label="Amount (LKR)" hideSteppers min={0} value={pay.amount} onChange={(_e, { value }) => setPay((p) => ({ ...p, amount: Number(value) || 0 }))} />
          <Select id="pm" labelText="Method" value={pay.method} onChange={(e) => setPay((p) => ({ ...p, method: e.target.value as PaymentMethod }))}>
            {paymentMethods.map((m) => <SelectItem key={m} value={m} text={splitWords(m)} />)}
          </Select>
          {pay.method === 'Cheque' && <>
            <TextInput id="cq" labelText="Cheque no. *" value={pay.chequeNo} onChange={(e) => setPay((p) => ({ ...p, chequeNo: e.target.value }))} />
            <DatePicker datePickerType="single" dateFormat="Y-m-d" onChange={(d: Date[]) => setPay((p) => ({ ...p, chequeDate: d[0]?.toLocaleDateString('en-CA') ?? '' }))}>
              <DatePickerInput id="cqd" labelText="Cheque date" placeholder="yyyy-mm-dd" />
            </DatePicker>
          </>}
          <TextInput id="ref" labelText="Reference" value={pay.reference} onChange={(e) => setPay((p) => ({ ...p, reference: e.target.value }))} />
        </Stack>
      </Modal>
    </>
  )
}
