import { Button } from '@carbon/react'
import { Printer } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { openPdf } from '../../lib/api'
import { formatAmount, formatDate, formatNumber } from '../../lib/format'
import { inventoryApi } from './api'

export default function ReorderPage() {
  const navigate = useNavigate()
  const items = useQuery({ queryKey: ['reorder'], queryFn: inventoryApi.reorder })
  return (
    <>
      <PageHeader title="Reorder suggestions" description="Products at or below their reorder level, with the last supplier and cost"
        actions={<Button kind="tertiary" renderIcon={Printer} onClick={() => openPdf('/reports/reorder', { format: 'pdf' })}>Print list</Button>} />
      <SimpleTable rows={items.data} loading={items.isLoading} rowKey={(r) => r.productId} onRowClick={(r) => navigate(`/products/${r.productId}`)} emptyText="Nothing to reorder."
        columns={[
          { key: 'n', header: 'Product', render: (r) => <>{r.name}<div className="cell-sub">{r.sku}{r.brand && ` · ${r.brand}`}</div></> },
          { key: 's', header: 'Stock', align: 'end', render: (r) => <span className={r.stock <= 0 ? 'text-negative' : ''}>{formatNumber(r.stock)}</span> },
          { key: 'l', header: 'Reorder level', align: 'end', render: (r) => formatNumber(r.reorderLevel) },
          { key: 'q', header: 'Suggested qty', align: 'end', render: (r) => <strong>{formatNumber(r.suggestedQty)}</strong> },
          { key: 'sup', header: 'Last supplier', render: (r) => r.lastSupplier ?? '—' },
          { key: 'c', header: 'Last cost', align: 'end', render: (r) => formatAmount(r.lastCost) },
          { key: 'd', header: 'Last purchase', render: (r) => formatDate(r.lastPurchaseDate) },
        ]} />
    </>
  )
}
