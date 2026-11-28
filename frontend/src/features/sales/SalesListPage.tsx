import { useState } from 'react'
import { Button, DatePicker, DatePickerInput, Select, SelectItem } from '@carbon/react'
import { Add } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { StatusTag } from '../../components/StatusTag'
import { ErrorNotice } from '../../components/States'
import { useDebounced } from '../../components/useDebounced'
import { addDays, formatAmount, formatDateTime, todayIso } from '../../lib/format'
import { salesApi, type SaleStatus } from './api'

export default function SalesListPage() {
  const navigate = useNavigate()
  const [from, setFrom] = useState(addDays(todayIso(), -6))
  const [to, setTo] = useState(todayIso())
  const [status, setStatus] = useState<SaleStatus | ''>('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const debounced = useDebounced(search)
  const q = { from, to, status: status || undefined, search: debounced, page, pageSize }
  const sales = useQuery({ queryKey: ['sales', q], queryFn: () => salesApi.list(q) })

  return (
    <>
      <PageHeader title="Sales history" actions={<Button renderIcon={Add} onClick={() => navigate('/pos')}>New sale</Button>} />
      <div className="filter-bar">
        <DatePicker datePickerType="range" dateFormat="Y-m-d" value={[from, to]}
          onChange={(d: Date[]) => { if (d[0]) setFrom(d[0].toLocaleDateString('en-CA')); if (d[1]) setTo(d[1].toLocaleDateString('en-CA')); setPage(1) }}>
          <DatePickerInput id="from" labelText="From" placeholder="yyyy-mm-dd" />
          <DatePickerInput id="to" labelText="To" placeholder="yyyy-mm-dd" />
        </DatePicker>
        <Select id="status" labelText="Status" value={status} onChange={(e) => setStatus(e.target.value as SaleStatus | '')}>
          <SelectItem value="" text="All" /><SelectItem value="Completed" text="Completed" /><SelectItem value="PartiallyReturned" text="Partly returned" />
          <SelectItem value="Returned" text="Returned" /><SelectItem value="Voided" text="Voided" />
        </Select>
      </div>
      {sales.error && <ErrorNotice error={sales.error} />}
      <SimpleTable rows={sales.data?.items} loading={sales.isLoading} rowKey={(s) => s.id} onRowClick={(s) => navigate(`/sales/${s.id}`)}
        search={{ value: search, onChange: setSearch, placeholder: 'Sale no., customer or vehicle' }}
        columns={[
          { key: 'no', header: 'Sale', render: (s) => <strong>{s.saleNo}</strong> },
          { key: 'date', header: 'Date', render: (s) => formatDateTime(s.saleDate) },
          { key: 'cust', header: 'Customer', render: (s) => s.customerName ?? 'Walk-in' },
          { key: 'seller', header: 'Seller', render: (s) => s.seller },
          { key: 'pay', header: 'Payment', render: (s) => s.paymentMethods || '—' },
          { key: 'total', header: 'Total', align: 'end', render: (s) => formatAmount(s.total) },
          { key: 'bal', header: 'Balance', align: 'end', render: (s) => (s.balanceAmount > 0 ? <span className="text-negative">{formatAmount(s.balanceAmount)}</span> : '—') },
          { key: 'status', header: 'Status', render: (s) => <StatusTag status={s.status} /> },
        ]}
        footer={sales.data && <Pager page={page} pageSize={pageSize} total={sales.data.total} onChange={(p, s) => { setPage(p); setPageSize(s) }} />} />
    </>
  )
}
