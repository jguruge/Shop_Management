import { useState } from 'react'
import { Button, Checkbox, Select, SelectItem, Tag } from '@carbon/react'
import { Add } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { RowActions } from '../../components/RowActions'
import { StatusTag } from '../../components/StatusTag'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { useAuth } from '../../auth/context'
import { ErrorNotice } from '../../components/States'
import { useDebounced } from '../../components/useDebounced'
import { formatAmount } from '../../lib/format'
import { CustomerFormModal } from './CustomerFormModal'
import { customersApi, customerTypeLabel, customerTypes, type CustomerDetail, type CustomerListItem, type CustomerType } from './api'

export default function CustomersPage() {
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [type, setType] = useState<CustomerType | ''>('')
  const [withBalance, setWithBalance] = useState(false)
  const [overdue, setOverdue] = useState(false)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const [adding, setAdding] = useState(false)
  const [editing, setEditing] = useState<CustomerDetail | null>(null)
  const { isManager } = useAuth()
  const remove = useConfirmDelete<CustomerListItem>({ what: 'customer', name: (c) => c.name, remove: (c) => customersApi.remove(c.id), invalidate: ['customers'],
    note: 'Customers with sales or payments can’t be deleted — block them instead.' })
  const debounced = useDebounced(search)
  const q = { search: debounced, type: type || undefined, withBalance: withBalance || undefined, overdue: overdue || undefined, page, pageSize }
  const customers = useQuery({ queryKey: ['customers', q], queryFn: () => customersApi.list(q) })

  return (
    <>
      <PageHeader title="Customers" description="Regular customers, garages and fleets — with credit and vehicles"
        actions={<Button renderIcon={Add} onClick={() => setAdding(true)}>Add customer</Button>} />
      <div className="filter-bar">
        <Select id="type" labelText="Type" value={type} onChange={(e) => { setType(e.target.value as CustomerType | ''); setPage(1) }}>
          <SelectItem value="" text="All types" />
          {customerTypes.map((t) => <SelectItem key={t} value={t} text={customerTypeLabel[t]} />)}
        </Select>
        <Checkbox id="bal" labelText="Owes money" checked={withBalance} onChange={(_e, { checked }) => { setWithBalance(checked); setPage(1) }} />
        <Checkbox id="od" labelText="Overdue" checked={overdue} onChange={(_e, { checked }) => { setOverdue(checked); setPage(1) }} />
      </div>
      {customers.error && <ErrorNotice error={customers.error} />}
      <SimpleTable rows={customers.data?.items} loading={customers.isLoading} rowKey={(c) => c.id} onRowClick={(c) => navigate(`/customers/${c.id}`)}
        search={{ value: search, onChange: (v) => { setSearch(v); setPage(1) }, placeholder: 'Name, mobile, NIC, code or vehicle no.' }}
        columns={[
          { key: 'name', header: 'Customer', render: (c) => <><strong>{c.name}</strong> {c.status === 'Blocked' && <StatusTag status="Blocked" />}<div className="cell-sub">{c.code} · {customerTypeLabel[c.type]}</div></> },
          { key: 'mobile', header: 'Mobile', render: (c) => c.mobile },
          { key: 'veh', header: 'Vehicles', render: (c) => c.vehicles.map((v) => <Tag key={v} size="sm" type="teal">{v}</Tag>) },
          { key: 'limit', header: 'Credit limit', align: 'end', render: (c) => (c.creditAllowed ? formatAmount(c.creditLimit) : '—') },
          { key: 'out', header: 'Outstanding', align: 'end', render: (c) => (c.outstanding > 0 ? formatAmount(c.outstanding) : '—') },
          { key: 'od', header: 'Overdue', align: 'end', render: (c) => (c.overdue > 0 ? <span className="text-negative">{formatAmount(c.overdue)}</span> : '—') },
          { key: 'x', header: '', width: '7rem', render: (c) => <RowActions name={c.name} onEdit={() => customersApi.get(c.id).then(setEditing)}
            onDelete={isManager ? () => remove.ask(c) : undefined} /> },
        ]}
        footer={customers.data && <Pager page={page} pageSize={pageSize} total={customers.data.total} onChange={(p, s) => { setPage(p); setPageSize(s) }} />} />
      {remove.modal}
      <CustomerFormModal open={!!editing} customer={editing} onClose={() => setEditing(null)} onSaved={() => setEditing(null)} />
      <CustomerFormModal open={adding} onClose={() => setAdding(false)} onSaved={(c) => { setAdding(false); navigate(`/customers/${c.id}`) }} />
    </>
  )
}
