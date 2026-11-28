import { useQuery } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { formatAmount, formatDateTime, formatNumber } from '../../lib/format'
import { customersApi } from '../customers/api'
import { productsApi } from '../products/api'
import { salesApi } from '../sales/api'

export default function SearchPage() {
  const q = useSearchParams()[0].get('q') ?? ''
  const navigate = useNavigate()
  const products = useQuery({ queryKey: ['search', 'products', q], queryFn: () => productsApi.list({ search: q, pageSize: 10 }), enabled: !!q })
  const customers = useQuery({ queryKey: ['search', 'customers', q], queryFn: () => customersApi.list({ search: q, pageSize: 10 }), enabled: !!q })
  const sales = useQuery({ queryKey: ['search', 'sales', q], queryFn: () => salesApi.list({ search: q, pageSize: 10 }), enabled: !!q })
  return (
    <>
      <PageHeader title={`Search: “${q}”`} />
      <div className="search-results">
        <SimpleTable title="Products" size="sm" rows={products.data?.items} loading={products.isLoading} rowKey={(p) => p.id} onRowClick={(p) => navigate(`/products/${p.id}`)} emptyText="No products."
          columns={[
            { key: 'n', header: 'Product', render: (p) => <>{p.name}<div className="cell-sub">{p.sku}</div></> },
            { key: 's', header: 'Stock', align: 'end', render: (p) => formatNumber(p.stockQuantity) },
            { key: 'p', header: 'Price', align: 'end', render: (p) => formatAmount(p.sellingPrice) },
          ]} />
        <SimpleTable title="Customers" size="sm" rows={customers.data?.items} loading={customers.isLoading} rowKey={(c) => c.id} onRowClick={(c) => navigate(`/customers/${c.id}`)} emptyText="No customers."
          columns={[
            { key: 'n', header: 'Customer', render: (c) => <>{c.name}<div className="cell-sub">{c.mobile}</div></> },
            { key: 'o', header: 'Owes', align: 'end', render: (c) => (c.outstanding ? formatAmount(c.outstanding) : '—') },
          ]} />
        <SimpleTable title="Sales" size="sm" rows={sales.data?.items} loading={sales.isLoading} rowKey={(s) => s.id} onRowClick={(s) => navigate(`/sales/${s.id}`)} emptyText="No sales."
          columns={[
            { key: 'n', header: 'Sale', render: (s) => <>{s.saleNo}<div className="cell-sub">{formatDateTime(s.saleDate)}</div></> },
            { key: 'c', header: 'Customer', render: (s) => s.customerName ?? 'Walk-in' },
            { key: 't', header: 'Total', align: 'end', render: (s) => formatAmount(s.total) },
          ]} />
      </div>
    </>
  )
}
