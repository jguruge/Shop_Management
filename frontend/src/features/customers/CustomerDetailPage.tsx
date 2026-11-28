import { useState } from 'react'
import {
  Button, DatePicker, DatePickerInput, InlineNotification, Modal, OverflowMenu, OverflowMenuItem, Select, SelectItem, Stack,
  Tab, TabList, TabPanel, TabPanels, Tabs, Tag, TextArea, TextInput, Tile,
} from '@carbon/react'
import { Money, Phone, Printer, ShoppingCart, Chat, Edit } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useParams } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { KpiTile } from '../../components/Kpi'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { StatusTag } from '../../components/StatusTag'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { ErrorNotice, PageLoading } from '../../components/States'
import { errorMessage, openPdf } from '../../lib/api'
import { addDays, formatAmount, formatDate, formatDateTime, formatMoney, splitWords, todayIso, whatsAppLink } from '../../lib/format'
import { receivablesApi } from '../receivables/api'
import { setCart } from '../sales/cart'
import { CustomerFormModal } from './CustomerFormModal'
import { ReceivePaymentModal } from './ReceivePaymentModal'
import { customerTypeLabel, customersApi } from './api'

export default function CustomerDetailPage() {
  const id = Number(useParams().id)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { isManager, isAdmin } = useAuth()
  const [editing, setEditing] = useState(false)
  const removeCustomer = useConfirmDelete<{ id: number; name: string }>({ what: 'customer', name: (x) => x.name, remove: (x) => customersApi.remove(x.id),
    invalidate: ['customers'], onDeleted: () => navigate('/customers'),
    note: 'Customers with sales or payments can’t be deleted — block them instead.' })
  const [paying, setPaying] = useState(false)
  const [message, setMessage] = useState<string | null>(null)
  const [from, setFrom] = useState(addDays(todayIso(), -90))
  const [to, setTo] = useState(todayIso())
  const [note, setNote] = useState('')
  const [promise, setPromise] = useState<string | null>(null)
  const [reminder, setReminder] = useState<{ open: boolean; language: string; text: string }>({ open: false, language: 'en', text: '' })
  const [reversing, setReversing] = useState<{ id: number; reason: string } | null>(null)
  const [writeOff, setWriteOff] = useState<{ id: number; reason: string } | null>(null)

  const customer = useQuery({ queryKey: ['customer', id], queryFn: () => customersApi.get(id) })
  const credits = useQuery({ queryKey: ['credits', id, 'all'], queryFn: () => receivablesApi.credits({ customerId: id, pageSize: 200 }) })
  const payments = useQuery({ queryKey: ['payments', id], queryFn: () => customersApi.payments(id) })
  const purchases = useQuery({ queryKey: ['purchases', id], queryFn: () => customersApi.purchases(id) })
  const statement = useQuery({ queryKey: ['statement', id, from, to], queryFn: () => customersApi.statement(id, from, to) })
  const notes = useQuery({ queryKey: ['notes', id], queryFn: () => customersApi.notes(id) })
  const reminders = useQuery({ queryKey: ['reminders', id], queryFn: () => customersApi.reminders(id) })

  const refresh = () => ['customer', 'credits', 'payments', 'statement', 'notes', 'reminders'].forEach((k) => queryClient.invalidateQueries({ queryKey: [k, id] }))
  const addNote = useMutation({ mutationFn: () => customersApi.addNote(id, note, promise), onSuccess: () => { setNote(''); setPromise(null); refresh() } })
  const sendReminder = useMutation({
    mutationFn: (channel: 'Sms' | 'WhatsApp') => customersApi.sendReminder(id, { channel, message: reminder.text }),
    onSuccess: (_r, channel) => {
      if (channel === 'WhatsApp') window.open(whatsAppLink(customer.data!.mobile, reminder.text), '_blank')
      setReminder((r) => ({ ...r, open: false }))
      setMessage(channel === 'Sms' ? 'Reminder sent by SMS.' : 'WhatsApp opened and reminder logged.')
      refresh()
    },
  })
  const reverse = useMutation({ mutationFn: () => customersApi.reversePayment(reversing!.id, reversing!.reason), onSuccess: () => { setReversing(null); refresh() } })
  const doWriteOff = useMutation({ mutationFn: () => receivablesApi.writeOff(writeOff!.id, writeOff!.reason), onSuccess: () => { setWriteOff(null); refresh() } })

  const openReminder = async (language = 'en') => {
    const { message: text } = await customersApi.reminderText(id, language)
    setReminder({ open: true, language, text })
  }

  if (customer.isLoading) return <PageLoading />
  if (customer.error || !customer.data) return <ErrorNotice error={customer.error} />
  const c = customer.data
  const a = c.account

  return (
    <>
      <PageHeader title={<>{c.name} {c.status === 'Blocked' && <StatusTag status="Blocked" size="md" />}</>} crumbs={[{ label: 'Customers', to: '/customers' }]}
        description={`${c.code} · ${customerTypeLabel[c.type]} · ${c.mobile}${c.nicOrBrn ? ` · ${c.nicOrBrn}` : ''}${c.city ? ` · ${c.city}` : ''}`}
        actions={<>
          <Button kind="tertiary" renderIcon={ShoppingCart} onClick={() => { setCart((x) => ({ ...x, customerId: id, vehicleNo: c.vehicles[0]?.vehicleNo ?? '' })); navigate('/pos') }}>New sale</Button>
          <Button kind="tertiary" renderIcon={Edit} onClick={() => setEditing(true)}>Edit</Button>
          <Button renderIcon={Money} onClick={() => setPaying(true)}>Receive payment</Button>
          <OverflowMenu flipped aria-label="More">
            <OverflowMenuItem itemText="Send reminder" disabled={a.outstanding <= 0} onClick={() => openReminder()} />
            <OverflowMenuItem itemText="Statement PDF" onClick={() => openPdf(`/customers/${id}/statement.pdf`, { from, to })} />
            {isManager && <OverflowMenuItem itemText="Delete customer" isDelete hasDivider onClick={() => removeCustomer.ask({ id: c.id, name: c.name })} />}
          </OverflowMenu>
        </>} />
      {message && <InlineNotification kind="success" title={message} lowContrast onClose={() => setMessage(null)} />}

      <div className="kpi-grid">
        <KpiTile label="Outstanding" value={a.outstanding} tone={a.outstanding > 0 ? 'warning' : 'default'} />
        <KpiTile label="Overdue" value={a.overdue} tone={a.overdue > 0 ? 'danger' : 'default'} />
        <KpiTile label={c.creditAllowed ? 'Available credit' : 'Credit'} value={c.creditAllowed ? a.availableCredit : 0} />
        <KpiTile label="Total purchases" value={a.totalPurchases} />
        <KpiTile label="Total paid" value={a.totalPaid} />
        {a.advance > 0 && <KpiTile label="Advance (credit balance)" value={a.advance} />}
      </div>
      <p className="form-hint">
        {c.creditAllowed ? `Credit limit ${formatMoney(c.creditLimit)}, ${c.creditPeriodDays} days. ` : 'Credit not allowed. '}
        {a.oldestUnpaidDate && `Oldest unpaid since ${formatDate(a.oldestUnpaidDate)}${a.overdueDays ? ` (${a.overdueDays} days overdue)` : ''}. `}
        {a.lastPaymentDate && `Last payment ${formatDate(a.lastPaymentDate)}.`}
        {' '}<a href={`tel:${c.mobile}`}><Phone size={14} /> Call</a>
        {' '}<a href={whatsAppLink(c.mobile, '')} target="_blank" rel="noreferrer"><Chat size={14} /> WhatsApp</a>
      </p>
      {c.vehicles.length > 0 && <div className="tag-row">{c.vehicles.map((v) => <Tag key={v.vehicleNo} type="teal">{v.vehicleNo} {v.make} {v.model}</Tag>)}</div>}

      <Tabs>
        <TabList aria-label="Customer account">
          <Tab>Credit sales</Tab><Tab>Payments</Tab><Tab>Purchases</Tab><Tab>Statement</Tab><Tab>Notes &amp; reminders</Tab>
        </TabList>
        <TabPanels>
          <TabPanel>
            <SimpleTable size="sm" rows={credits.data?.items} loading={credits.isLoading} rowKey={(x) => x.id} emptyText="No credit sales."
              columns={[
                { key: 'no', header: 'Sale', render: (x) => <a href={`/sales/${x.saleId}`} onClick={(e) => { e.preventDefault(); navigate(`/sales/${x.saleId}`) }}>{x.saleNo}</a> },
                { key: 'date', header: 'Date', render: (x) => formatDate(x.saleDate) },
                { key: 'items', header: 'Items', render: (x) => <span className="cell-sub">{x.items}</span> },
                { key: 'credit', header: 'Credit', align: 'end', render: (x) => formatAmount(x.creditAmount) },
                { key: 'paid', header: 'Paid', align: 'end', render: (x) => formatAmount(x.paidAmount + x.returnCredit) },
                { key: 'bal', header: 'Balance', align: 'end', render: (x) => formatAmount(x.balance) },
                { key: 'due', header: 'Due', render: (x) => <>{formatDate(x.dueDate)}{x.daysOverdue > 0 && <div className="cell-sub text-negative">{x.daysOverdue} days overdue</div>}</> },
                { key: 'status', header: 'Status', render: (x) => <StatusTag status={x.status} /> },
                ...(isAdmin ? [{ key: 'wo', header: '', render: (x: { id: number; balance: number; status: string }) => x.balance > 0 && x.status !== 'WrittenOff' ? <Button kind="ghost" size="sm" onClick={() => setWriteOff({ id: x.id, reason: '' })}>Write off</Button> : null }] : []),
              ]} />
          </TabPanel>
          <TabPanel>
            <SimpleTable size="sm" rows={payments.data} loading={payments.isLoading} rowKey={(p) => p.id} emptyText="No payments yet."
              columns={[
                { key: 'no', header: 'Receipt', render: (p) => p.receiptNo },
                { key: 'date', header: 'Date', render: (p) => formatDateTime(p.paymentDate) },
                { key: 'm', header: 'Method', render: (p) => splitWords(p.method) + (p.chequeNo ? ` #${p.chequeNo}` : '') },
                { key: 'a', header: 'Amount', align: 'end', render: (p) => formatAmount(p.amount) },
                { key: 'alloc', header: 'Applied to', render: (p) => <span className="cell-sub">{p.allocations.map((x) => `${x.saleNo} ${formatAmount(x.amount)}`).join(', ')}{p.unallocatedAmount > 0 && ` · advance ${formatAmount(p.unallocatedAmount)}`}</span> },
                { key: 's', header: 'Status', render: (p) => <StatusTag status={p.status} /> },
                { key: 'act', header: '', render: (p) => <>
                  <Button kind="ghost" size="sm" hasIconOnly renderIcon={Printer} iconDescription="Receipt" onClick={() => openPdf(`/customer-payments/${p.id}/receipt.pdf`)} />
                  {isManager && p.status === 'Active' && <Button kind="ghost" size="sm" onClick={() => setReversing({ id: p.id, reason: '' })}>Reverse</Button>}
                </> },
              ]} />
          </TabPanel>
          <TabPanel>
            <SimpleTable size="sm" rows={purchases.data} loading={purchases.isLoading} rowKey={(p) => p.saleId} onRowClick={(p) => navigate(`/sales/${p.saleId}`)}
              columns={[
                { key: 'no', header: 'Sale', render: (p) => p.saleNo },
                { key: 'd', header: 'Date', render: (p) => formatDateTime(p.date) },
                { key: 'v', header: 'Vehicle', render: (p) => p.vehicleNo ?? '—' },
                { key: 'i', header: 'Items', render: (p) => <span className="cell-sub">{p.items}</span> },
                { key: 't', header: 'Total', align: 'end', render: (p) => formatAmount(p.total) },
                { key: 's', header: 'Status', render: (p) => <StatusTag status={p.status} /> },
              ]} />
          </TabPanel>
          <TabPanel>
            <div className="filter-bar">
              <DatePicker datePickerType="range" dateFormat="Y-m-d" value={[from, to]}
                onChange={(d: Date[]) => { if (d[0]) setFrom(d[0].toLocaleDateString('en-CA')); if (d[1]) setTo(d[1].toLocaleDateString('en-CA')) }}>
                <DatePickerInput id="sfrom" labelText="From" placeholder="yyyy-mm-dd" />
                <DatePickerInput id="sto" labelText="To" placeholder="yyyy-mm-dd" />
              </DatePicker>
              <Button kind="tertiary" renderIcon={Printer} onClick={() => openPdf(`/customers/${id}/statement.pdf`, { from, to })}>PDF</Button>
            </div>
            {statement.data && (
              <SimpleTable size="sm" rows={statement.data.lines} rowKey={(l) => l.reference + l.date}
                description={`Opening balance ${formatMoney(statement.data.openingBalance)} · Closing balance ${formatMoney(statement.data.closingBalance)}`}
                columns={[
                  { key: 'd', header: 'Date', render: (l) => formatDate(l.date) },
                  { key: 't', header: 'Type', render: (l) => l.type },
                  { key: 'r', header: 'Reference', render: (l) => l.reference },
                  { key: 'x', header: 'Details', render: (l) => <span className="cell-sub">{l.description}</span> },
                  { key: 'dr', header: 'Debit', align: 'end', render: (l) => (l.debit ? formatAmount(l.debit) : '') },
                  { key: 'cr', header: 'Credit', align: 'end', render: (l) => (l.credit ? formatAmount(l.credit) : '') },
                  { key: 'b', header: 'Balance', align: 'end', render: (l) => formatAmount(l.balance) },
                ]} />
            )}
          </TabPanel>
          <TabPanel>
            <Stack gap={5}>
              <Tile>
                <Stack gap={4}>
                  <TextArea id="note" labelText="Follow-up note" placeholder="e.g. Called — will pay on Friday" rows={2} value={note} onChange={(e) => setNote(e.target.value)} />
                  <div className="inline-row">
                    <DatePicker datePickerType="single" dateFormat="Y-m-d" onChange={(d: Date[]) => setPromise(d[0]?.toLocaleDateString('en-CA') ?? null)}>
                      <DatePickerInput id="promise" labelText="Promised to pay on (optional)" placeholder="yyyy-mm-dd" />
                    </DatePicker>
                    <Button disabled={!note || addNote.isPending} onClick={() => addNote.mutate()}>Add note</Button>
                    <Button kind="tertiary" disabled={a.outstanding <= 0} onClick={() => openReminder()}>Send reminder</Button>
                  </div>
                </Stack>
              </Tile>
              <SimpleTable title="Notes" size="sm" rows={notes.data} rowKey={(n) => n.id} emptyText="No notes yet."
                columns={[
                  { key: 'd', header: 'Date', render: (n) => formatDateTime(n.createdAt) },
                  { key: 'n', header: 'Note', render: (n) => n.note },
                  { key: 'p', header: 'Promise', render: (n) => formatDate(n.promiseDate) },
                  { key: 'b', header: 'By', render: (n) => n.createdBy ?? '—' },
                ]} />
              <SimpleTable title="Reminders sent" size="sm" rows={reminders.data} rowKey={(r) => r.id} emptyText="No reminders sent."
                columns={[
                  { key: 'd', header: 'Date', render: (r) => formatDateTime(r.sentAt) },
                  { key: 'c', header: 'Channel', render: (r) => r.channel },
                  { key: 's', header: 'Status', render: (r) => r.status },
                  { key: 'm', header: 'Message', render: (r) => <span className="cell-sub">{r.message}</span> },
                ]} />
            </Stack>
          </TabPanel>
        </TabPanels>
      </Tabs>

      {removeCustomer.modal}
      <CustomerFormModal open={editing} customer={c} onClose={() => setEditing(false)} onSaved={() => { setEditing(false); refresh() }} />
      <ReceivePaymentModal open={paying} customerId={id} customerName={c.name} onClose={() => setPaying(false)}
        onDone={(p) => { setPaying(false); setMessage(`${p.receiptNo}: ${formatMoney(p.amount)} received. Remaining balance ${formatMoney(p.balanceAfter)}.`); refresh(); openPdf(`/customer-payments/${p.id}/receipt.pdf`) }} />

      <Modal open={reminder.open} modalHeading="Payment reminder" primaryButtonText="Send SMS" secondaryButtonText="Cancel"
        onRequestClose={() => setReminder((r) => ({ ...r, open: false }))} onRequestSubmit={() => sendReminder.mutate('Sms')}>
        <Stack gap={5}>
          {sendReminder.error && <InlineNotification kind="error" title="Not sent" subtitle={errorMessage(sendReminder.error)} lowContrast hideCloseButton />}
          <Select id="lang" labelText="Language" value={reminder.language} onChange={(e) => openReminder(e.target.value)}>
            <SelectItem value="en" text="English" /><SelectItem value="si" text="සිංහල (Sinhala)" />
          </Select>
          <TextArea id="msg" labelText="Message" rows={4} value={reminder.text} onChange={(e) => setReminder((r) => ({ ...r, text: e.target.value }))} />
          <Button kind="tertiary" onClick={() => sendReminder.mutate('WhatsApp')}>Send via WhatsApp instead</Button>
        </Stack>
      </Modal>

      <Modal open={!!reversing} danger modalHeading="Reverse payment?" primaryButtonText="Reverse" secondaryButtonText="Cancel"
        primaryButtonDisabled={!reversing?.reason} onRequestClose={() => setReversing(null)} onRequestSubmit={() => reverse.mutate()}>
        {reverse.error && <InlineNotification kind="error" title="Not reversed" subtitle={errorMessage(reverse.error)} lowContrast hideCloseButton />}
        <p>The bills this payment covered become unpaid again (e.g. a bounced cheque).</p>
        <TextInput id="rev" labelText="Reason *" value={reversing?.reason ?? ''} onChange={(e) => setReversing((r) => r && { ...r, reason: e.target.value })} />
      </Modal>

      <Modal open={!!writeOff} danger modalHeading="Write off bad debt?" primaryButtonText="Write off" secondaryButtonText="Cancel"
        primaryButtonDisabled={!writeOff?.reason} onRequestClose={() => setWriteOff(null)} onRequestSubmit={() => doWriteOff.mutate()}>
        {doWriteOff.error && <InlineNotification kind="error" title="Not written off" subtitle={errorMessage(doWriteOff.error)} lowContrast hideCloseButton />}
        <TextInput id="wo" labelText="Reason *" value={writeOff?.reason ?? ''} onChange={(e) => setWriteOff((w) => w && { ...w, reason: e.target.value })} />
      </Modal>
    </>
  )
}
