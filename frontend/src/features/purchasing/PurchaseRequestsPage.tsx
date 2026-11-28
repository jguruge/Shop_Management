import { useState } from 'react'
import { Button, Select, SelectItem } from '@carbon/react'
import { Add, DocumentPdf } from '@carbon/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { RowActions } from '../../components/RowActions'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { StatusTag } from '../../components/StatusTag'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { useDebounced } from '../../components/useDebounced'
import { openPdf } from '../../lib/api'
import { formatDate, formatNumber } from '../../lib/format'
import { purchaseRequestsApi, type PurchaseRequestListItem, type PurchaseRequestStatus } from './api'

// Purchase requests: what we ask suppliers to supply, shared with them as a PDF
export default function PurchaseRequestsPage() {
  const navigate = useNavigate()
  const [status, setStatus] = useState<PurchaseRequestStatus | ''>('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const debounced = useDebounced(search.trim())
  const q = { status: status || undefined, search: debounced || undefined, page, pageSize: 25 }
  const requests = useQuery({ queryKey: ['purchaseRequests', q], queryFn: () => purchaseRequestsApi.list(q), placeholderData: keepPreviousData })
  const remove = useConfirmDelete<PurchaseRequestListItem>({ what: 'draft request', name: (r) => `${r.requestNo} — ${r.supplierName}`,
    remove: (r) => purchaseRequestsApi.remove(r.id), invalidate: ['purchaseRequests'],
    note: 'Only drafts can be deleted. Cancel a request that was already sent.' })

  return (
    <>
      <PageHeader title="Purchase requests" description="Choose the items and quantities you need, then send the supplier a PDF with your logo."
        actions={<Button renderIcon={Add} onClick={() => navigate('/purchasing/requests/new')}>New purchase request</Button>} />
      <div className="filter-bar">
        <Select id="pr-status" labelText="Status" value={status} onChange={(e) => { setStatus(e.target.value as PurchaseRequestStatus | ''); setPage(1) }}>
          <SelectItem value="" text="All" /><SelectItem value="Draft" text="Draft" /><SelectItem value="Sent" text="Sent" /><SelectItem value="Cancelled" text="Cancelled" />
        </Select>
      </div>
      <SimpleTable rows={requests.data?.items} loading={requests.isLoading} rowKey={(r) => r.id} onRowClick={(r) => navigate(`/purchasing/requests/${r.id}`)}
        search={{ value: search, onChange: (v) => { setSearch(v); setPage(1) }, placeholder: 'Request no., supplier or item' }}
        emptyText={debounced || status ? 'No request matches.' : 'No purchase requests yet.'}
        columns={[
          { key: 'no', header: 'Request', render: (r) => <><strong>{r.requestNo}</strong>{r.createdBy && <div className="cell-sub">by {r.createdBy}</div>}</> },
          { key: 's', header: 'Supplier', render: (r) => r.supplierName },
          { key: 'd', header: 'Date', render: (r) => formatDate(r.requestDate) },
          { key: 'n', header: 'Needed by', render: (r) => formatDate(r.neededBy) },
          { key: 'l', header: 'Items', align: 'end', render: (r) => <>{r.lineCount}<div className="cell-sub">qty {formatNumber(r.totalQuantity)}</div></> },
          { key: 'st', header: 'Status', render: (r) => <StatusTag status={r.status} /> },
          { key: 'pdf', header: '', width: '4rem', render: (r) => (
            <Button kind="ghost" size="sm" hasIconOnly renderIcon={DocumentPdf} iconDescription={`PDF ${r.requestNo}`}
              onClick={(e) => { e.stopPropagation(); void openPdf(purchaseRequestsApi.pdfPath(r.id)) }} />
          ) },
          { key: 'x', header: '', width: '7rem', render: (r) => r.status === 'Draft'
            ? <RowActions name={`request ${r.requestNo}`} onEdit={() => navigate(`/purchasing/requests/${r.id}`)} onDelete={() => remove.ask(r)} />
            : null },
        ]}
        footer={requests.data && requests.data.total > 25 && <Pager page={page} pageSize={25} total={requests.data.total} onChange={(p) => setPage(p)} />} />
      {remove.modal}
    </>
  )
}
