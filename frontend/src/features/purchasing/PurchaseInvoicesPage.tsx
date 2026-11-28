import { useState } from 'react'
import { Button, Checkbox, Select, SelectItem, Tag } from '@carbon/react'
import { Add, DocumentImport } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { RowActions } from '../../components/RowActions'
import { StatusTag } from '../../components/StatusTag'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { useDebounced } from '../../components/useDebounced'
import { formatAmount, formatDate } from '../../lib/format'
import { purchasingApi, type InvoiceListItem, type InvoiceStatus } from './api'

export default function PurchaseInvoicesPage() {
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const [status, setStatus] = useState<InvoiceStatus | ''>('')
  const [unpaid, setUnpaid] = useState(params.get('unpaid') === 'true')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const debounced = useDebounced(search)
  const remove = useConfirmDelete<InvoiceListItem>({ what: 'draft invoice', name: (i) => `${i.supplierInvoiceNo} — ${i.supplierName}`,
    remove: (i) => purchasingApi.deleteDraft(i.id), invalidate: ['purchaseInvoices'],
    note: 'Only drafts can be deleted. A posted invoice has already added stock — an admin can unpost it first.' })
  const q = { status: status || undefined, unpaid: unpaid || undefined, search: debounced, page, pageSize: 25 }
  const invoices = useQuery({ queryKey: ['purchaseInvoices', q], queryFn: () => purchasingApi.invoices(q) })
  return (
    <>
      <PageHeader title="Purchase invoices" description="Goods received from suppliers. Posting adds stock and updates cost prices."
        actions={<>
          <Button kind="tertiary" renderIcon={Add} onClick={() => navigate('/purchasing/invoices/new')}>Enter manually</Button>
          <Button renderIcon={DocumentImport} onClick={() => navigate('/purchasing/upload')}>Upload invoice photo</Button>
        </>} />
      <div className="filter-bar">
        <Select id="st" labelText="Status" value={status} onChange={(e) => setStatus(e.target.value as InvoiceStatus | '')}>
          <SelectItem value="" text="All" /><SelectItem value="Draft" text="Draft" /><SelectItem value="Posted" text="Posted" />
        </Select>
        <Checkbox id="unpaid" labelText="Unpaid only" checked={unpaid} onChange={(_e, { checked }) => setUnpaid(checked)} />
      </div>
      <SimpleTable rows={invoices.data?.items} loading={invoices.isLoading} rowKey={(i) => i.id} onRowClick={(i) => navigate(`/purchasing/invoices/${i.id}`)}
        search={{ value: search, onChange: setSearch, placeholder: 'Invoice no. or supplier' }}
        columns={[
          { key: 'no', header: 'Invoice', render: (i) => <><strong>{i.supplierInvoiceNo}</strong> {i.source === 'Ocr' && <Tag size="sm" type="purple">OCR</Tag>}</> },
          { key: 's', header: 'Supplier', render: (i) => i.supplierName },
          { key: 'd', header: 'Date', render: (i) => formatDate(i.invoiceDate) },
          { key: 'due', header: 'Due', render: (i) => formatDate(i.dueDate) },
          { key: 'l', header: 'Lines', align: 'end', render: (i) => i.lineCount },
          { key: 't', header: 'Total', align: 'end', render: (i) => formatAmount(i.grandTotal) },
          { key: 'b', header: 'Balance', align: 'end', render: (i) => (i.balance ? <span className="text-negative">{formatAmount(i.balance)}</span> : '—') },
          { key: 'st', header: 'Status', render: (i) => <StatusTag status={i.status} /> },
          { key: 'x', header: '', width: '7rem', render: (i) => i.status === 'Draft'
            ? <RowActions name={`draft ${i.supplierInvoiceNo}`} onEdit={() => navigate(`/purchasing/invoices/${i.id}`)} onDelete={() => remove.ask(i)} />
            : null },
        ]}
        footer={invoices.data && <Pager page={page} pageSize={25} total={invoices.data.total} onChange={(p) => setPage(p)} />} />
      {remove.modal}
    </>
  )
}
