import { useState } from 'react'
import { Select, SelectItem } from '@carbon/react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { useDebounced } from '../../components/useDebounced'
import { formatAmount, formatDateTime, formatNumber, splitWords } from '../../lib/format'
import { inventoryApi, type MovementType } from './api'

const types: MovementType[] = ['OpeningBalance', 'Purchase', 'Sale', 'SalesReturn', 'PurchaseReturn', 'Adjustment', 'SaleVoid']

export default function MovementsPage() {
  const navigate = useNavigate()
  const [type, setType] = useState<MovementType | ''>('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const debounced = useDebounced(search)
  const q = { type: type || undefined, search: debounced, page, pageSize: 50 }
  const movements = useQuery({ queryKey: ['movements', q], queryFn: () => inventoryApi.movements(q) })
  return (
    <>
      <PageHeader title="Stock movements" description="Every stock change: purchases, sales, returns and adjustments" />
      <div className="filter-bar">
        <Select id="t" labelText="Type" value={type} onChange={(e) => { setType(e.target.value as MovementType | ''); setPage(1) }}>
          <SelectItem value="" text="All" />
          {types.map((t) => <SelectItem key={t} value={t} text={splitWords(t)} />)}
        </Select>
      </div>
      <SimpleTable rows={movements.data?.items} loading={movements.isLoading} rowKey={(m) => m.id} onRowClick={(m) => navigate(`/products/${m.productId}`)}
        search={{ value: search, onChange: setSearch, placeholder: 'Product, SKU or reference' }}
        columns={[
          { key: 'd', header: 'Date', render: (m) => formatDateTime(m.occurredAt) },
          { key: 'p', header: 'Product', render: (m) => <>{m.productName}<div className="cell-sub">{m.sku}</div></> },
          { key: 't', header: 'Type', render: (m) => splitWords(m.type) + (m.reason ? ` · ${splitWords(m.reason)}` : '') },
          { key: 'q', header: 'In / out', align: 'end', render: (m) => <span className={m.quantity < 0 ? 'text-negative' : 'text-positive'}>{m.quantity > 0 ? '+' : ''}{formatNumber(m.quantity)}</span> },
          { key: 'b', header: 'Balance', align: 'end', render: (m) => formatNumber(m.balanceAfter) },
          { key: 'c', header: 'Unit cost', align: 'end', render: (m) => formatAmount(m.unitCost) },
          { key: 'r', header: 'Reference', render: (m) => m.referenceNo ?? '—' },
          { key: 'n', header: 'Note / by', render: (m) => <span className="cell-sub">{[m.note, m.createdBy].filter(Boolean).join(' · ')}</span> },
        ]}
        footer={movements.data && <Pager page={page} pageSize={50} total={movements.data.total} onChange={(p) => setPage(p)} />} />
    </>
  )
}
