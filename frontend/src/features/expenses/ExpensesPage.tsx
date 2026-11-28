import { useRef, useState } from 'react'
import { Button, Checkbox, DatePicker, DatePickerInput, InlineNotification, Modal, NumberInput, Select, SelectItem, Stack, Tag, TextInput } from '@carbon/react'
import { Add, Attachment, Category } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useAuth } from '../../auth/context'
import { PageHeader } from '../../components/PageHeader'
import { RowActions } from '../../components/RowActions'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { errorMessage, openPdf } from '../../lib/api'
import { addDays, formatAmount, formatDate, splitWords, todayIso } from '../../lib/format'
import { paymentMethods, type PaymentMethod } from '../../lib/types'
import { expensesApi, type Expense, type ExpenseType, type SaveExpense } from './api'

export default function ExpensesPage() {
  const queryClient = useQueryClient()
  const { isManager } = useAuth()
  const [from, setFrom] = useState(addDays(todayIso(), -30))
  const [to, setTo] = useState(todayIso())
  const [page, setPage] = useState(1)
  const [form, setForm] = useState<SaveExpense | null>(null)
  const [editId, setEditId] = useState<number | null>(null)
  const [managingTypes, setManagingTypes] = useState(false)
  const [receiptFor, setReceiptFor] = useState<number | null>(null)
  const fileInput = useRef<HTMLInputElement>(null)
  const types = useQuery({ queryKey: ['expenseTypes'], queryFn: expensesApi.types })
  const q = { from, to, page, pageSize: 25 }
  const expenses = useQuery({ queryKey: ['expenses', q], queryFn: () => expensesApi.list(q) })
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['expenses'] })
  const save = useMutation({ mutationFn: () => expensesApi.save(editId, form!), onSuccess: () => { setForm(null); setEditId(null); refresh() } })
  const remove = useConfirmDelete<Expense>({ what: 'expense', name: (e) => `${e.expenseType} — LKR ${formatAmount(e.amount)} on ${formatDate(e.expenseDate)}`,
    remove: (e) => expensesApi.remove(e.id), invalidate: ['expenses'] })
  const startEdit = (e: Expense) => {
    setEditId(e.id)
    setForm({ expenseDate: e.expenseDate, expenseTypeId: e.expenseTypeId, amount: e.amount, method: e.method, paidTo: e.paidTo, note: e.note })
  }
  const upload = useMutation({ mutationFn: (file: File) => expensesApi.uploadReceipt(receiptFor!, file), onSuccess: refresh })

  return (
    <>
      <PageHeader title="Expenses" description={isManager ? 'Shop expenses by type' : 'Petty cash expenses you recorded'}
        actions={<>
          {isManager && <Button kind="tertiary" renderIcon={Category} onClick={() => setManagingTypes(true)}>Manage types</Button>}
          <Button renderIcon={Add} onClick={() => { setEditId(null); setForm({ expenseDate: todayIso(), expenseTypeId: types.data?.[0]?.id ?? 1, amount: 0, method: 'Cash' }) }}>Record expense</Button>
        </>} />
      <div className="filter-bar">
        <DatePicker datePickerType="range" dateFormat="Y-m-d" value={[from, to]}
          onChange={(d: Date[]) => { if (d[0]) setFrom(d[0].toLocaleDateString('en-CA')); if (d[1]) setTo(d[1].toLocaleDateString('en-CA')) }}>
          <DatePickerInput id="ef" labelText="From" placeholder="yyyy-mm-dd" />
          <DatePickerInput id="et" labelText="To" placeholder="yyyy-mm-dd" />
        </DatePicker>
      </div>
      <SimpleTable rows={expenses.data?.items} loading={expenses.isLoading} rowKey={(e) => e.id}
        description={expenses.data && `Total LKR ${formatAmount(expenses.data.items.reduce((s, e) => s + e.amount, 0))} on this page`}
        columns={[
          { key: 'd', header: 'Date', render: (e) => formatDate(e.expenseDate) },
          { key: 't', header: 'Type', render: (e) => e.expenseType },
          { key: 'p', header: 'Paid to', render: (e) => e.paidTo ?? '—' },
          { key: 'n', header: 'Note', render: (e) => <span className="cell-sub">{e.note}</span> },
          { key: 'm', header: 'Method', render: (e) => splitWords(e.method) },
          { key: 'a', header: 'Amount', align: 'end', render: (e) => formatAmount(e.amount) },
          { key: 'b', header: 'By', render: (e) => e.createdBy ?? '—' },
          { key: 'x', header: '', render: (e) => <div className="row-actions">
            {e.hasReceipt
              ? <Button kind="ghost" size="sm" hasIconOnly renderIcon={Attachment} iconDescription="View receipt" onClick={() => openPdf(`/expenses/${e.id}/receipt`)} />
              : <Button kind="ghost" size="sm" onClick={() => { setReceiptFor(e.id); fileInput.current?.click() }}>Add receipt</Button>}
            {isManager && <RowActions name="expense" onEdit={() => startEdit(e)} onDelete={() => remove.ask(e)} />}
          </div> },
        ]}
        footer={expenses.data && <Pager page={page} pageSize={25} total={expenses.data.total} onChange={(p) => setPage(p)} />} />
      <input ref={fileInput} type="file" hidden accept="image/*,application/pdf" onChange={(e) => e.target.files?.[0] && upload.mutate(e.target.files[0])} />

      {remove.modal}
      <ExpenseTypesModal open={managingTypes} onClose={() => setManagingTypes(false)} />

      <Modal open={!!form} modalHeading={editId ? 'Edit expense' : 'Record expense'} primaryButtonText={editId ? 'Update' : 'Save'} secondaryButtonText="Cancel"
        primaryButtonDisabled={!form?.amount || save.isPending}
        onRequestClose={() => { setForm(null); setEditId(null); save.reset() }} onRequestSubmit={() => save.mutate()}>
        {form && (
          <Stack gap={5}>
            {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
            <DatePicker datePickerType="single" dateFormat="Y-m-d" value={form.expenseDate ?? undefined} onChange={(d: Date[]) => setForm({ ...form, expenseDate: d[0]?.toLocaleDateString('en-CA') })}>
              <DatePickerInput id="xd" labelText="Date" placeholder="yyyy-mm-dd" />
            </DatePicker>
            <Select id="xt" labelText="Type" value={form.expenseTypeId} onChange={(e) => setForm({ ...form, expenseTypeId: Number(e.target.value) })}>
              {types.data?.filter((t) => t.isActive || t.id === form.expenseTypeId).map((t) => <SelectItem key={t.id} value={t.id} text={t.name} />)}
            </Select>
            <NumberInput id="xa" label="Amount (LKR)" hideSteppers min={0} value={form.amount} onChange={(_e, { value }) => setForm({ ...form, amount: Number(value) || 0 })} />
            <Select id="xm" labelText="Paid by" value={form.method} disabled={!isManager} onChange={(e) => setForm({ ...form, method: e.target.value as PaymentMethod })}>
              {paymentMethods.map((m) => <SelectItem key={m} value={m} text={splitWords(m)} />)}
            </Select>
            <TextInput id="xp" labelText="Paid to" value={form.paidTo ?? ''} onChange={(e) => setForm({ ...form, paidTo: e.target.value })} />
            <TextInput id="xn" labelText="Note" value={form.note ?? ''} onChange={(e) => setForm({ ...form, note: e.target.value })} />
          </Stack>
        )}
      </Modal>
    </>
  )
}

// Add, rename, deactivate or delete expense types
function ExpenseTypesModal({ open, onClose }: { open: boolean; onClose: () => void }) {
  const queryClient = useQueryClient()
  const types = useQuery({ queryKey: ['expenseTypes'], queryFn: expensesApi.types, enabled: open })
  const [edit, setEdit] = useState<{ id: number | null; name: string; isActive: boolean } | null>(null)
  const [confirm, setConfirm] = useState<ExpenseType | null>(null)
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['expenseTypes'] })
  const save = useMutation({ mutationFn: () => expensesApi.saveType(edit!.id, { name: edit!.name.trim(), isActive: edit!.isActive }), onSuccess: () => { setEdit(null); refresh() } })
  const remove = useMutation({ mutationFn: (t: ExpenseType) => expensesApi.deleteType(t.id), onSuccess: () => { setConfirm(null); refresh() } })
  const error = save.error ?? remove.error

  return (
    <Modal open={open} passiveModal size="md" modalHeading="Expense types" onRequestClose={() => { setEdit(null); setConfirm(null); onClose() }}>
      <Stack gap={5}>
        {error && <InlineNotification kind="error" title={errorMessage(error)} lowContrast hideCloseButton />}
        {edit ? (
          <div className="inline-row">
            <TextInput id="et-name" labelText={edit.id ? 'Rename type' : 'New type'} value={edit.name} autoFocus onChange={(e) => setEdit({ ...edit, name: e.target.value })} />
            <Checkbox id="et-active" labelText="Active" checked={edit.isActive} onChange={(_e, { checked }) => setEdit({ ...edit, isActive: checked })} />
            <Button disabled={!edit.name.trim() || save.isPending} onClick={() => save.mutate()}>{edit.id ? 'Update' : 'Add'}</Button>
            <Button kind="ghost" onClick={() => { setEdit(null); save.reset() }}>Cancel</Button>
          </div>
        ) : (
          <div><Button kind="tertiary" size="sm" renderIcon={Add} onClick={() => setEdit({ id: null, name: '', isActive: true })}>Add type</Button></div>
        )}
        <SimpleTable size="sm" rows={types.data} loading={types.isLoading} rowKey={(t) => t.id}
          columns={[
            { key: 'n', header: 'Type', render: (t) => <>{t.name} {!t.isActive && <Tag size="sm" type="cool-gray">Inactive</Tag>}</> },
            {
              key: 'x', header: '', width: '14rem', render: (t) => confirm?.id === t.id ? (
                <div className="row-actions">
                  <Button kind="danger" size="sm" disabled={remove.isPending} onClick={() => remove.mutate(t)}>Delete {t.name}</Button>
                  <Button kind="ghost" size="sm" onClick={() => { setConfirm(null); remove.reset() }}>Keep</Button>
                </div>
              ) : (
                <RowActions name={t.name} onEdit={() => { setConfirm(null); setEdit({ id: t.id, name: t.name, isActive: t.isActive }) }}
                  onDelete={() => { setEdit(null); remove.reset(); setConfirm(t) }} />
              ),
            },
          ]} />
        <p className="form-hint">Types already used by expenses can’t be deleted — untick “Active” to hide them from new expenses.</p>
      </Stack>
    </Modal>
  )
}
