import { useState } from 'react'
import { Button, Dropdown, Tag } from '@carbon/react'
import { Add, Download, Printer } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable, Pager, type Column } from '../../components/SimpleTable'
import { RowActions } from '../../components/RowActions'
import { StatusTag } from '../../components/StatusTag'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { ErrorNotice } from '../../components/States'
import { useDebounced } from '../../components/useDebounced'
import { download } from '../../lib/api'
import { formatAmount, formatNumber, todayIso } from '../../lib/format'
import { catalogApi, flattenCategories } from '../catalog/api'
import { productsApi, type ProductListItem, type StockStatus } from './api'

export default function ProductListPage() {
  const navigate = useNavigate()
  const { isManager } = useAuth()
  const [params, setParams] = useSearchParams()
  const [search, setSearch] = useState(params.get('search') ?? '')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const categoryId = params.get('categoryId') ? Number(params.get('categoryId')) : undefined
  const brandId = params.get('brandId') ? Number(params.get('brandId')) : undefined
  const stockStatus = (params.get('stock') as StockStatus) || undefined
  const debounced = useDebounced(search)

  const query = { search: debounced, categoryId, brandId, stockStatus, page, pageSize }
  const products = useQuery({ queryKey: ['products', query], queryFn: () => productsApi.list(query) })
  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const brands = useQuery({ queryKey: ['brands'], queryFn: catalogApi.brands })

  const setFilter = (key: string, value: string | number | undefined) => {
    const next = new URLSearchParams(params)
    if (value === undefined || value === '') next.delete(key)
    else next.set(key, String(value))
    setParams(next, { replace: true })
    setPage(1)
  }

  const categoryItems = [{ id: 0, label: 'All categories' }, ...flattenCategories(tree.data ?? [])]
  const brandItems = [{ id: 0, name: 'All brands' }, ...(brands.data ?? [])]
  const stockItems = [{ id: '', label: 'Any stock' }, { id: 'InStock', label: 'In stock' }, { id: 'Low', label: 'Low stock' }, { id: 'Out', label: 'Out of stock' }]

  const remove = useConfirmDelete<ProductListItem>({ what: 'product', name: (p) => p.name, remove: (p) => productsApi.remove(p.id), invalidate: ['products'],
    note: 'A product registered by mistake can be deleted together with its opening stock. Once it has been sold or purchased, mark it inactive instead.' })
  const columns: Column<ProductListItem>[] = [
    { key: 'sku', header: 'SKU', render: (p) => <code>{p.sku}</code> },
    { key: 'name', header: 'Product', render: (p) => <><strong>{p.name}</strong>{p.status !== 'Active' && <> <StatusTag status={p.status} /></>}<div className="cell-sub">{[p.brand, p.category].filter(Boolean).join(' · ')}</div></> },
    { key: 'stock', header: 'Stock', align: 'end', render: (p) => <>{formatNumber(p.stockQuantity)} {p.unit} {p.stockStatus !== 'InStock' && <StatusTag status={p.stockStatus} />}</> },
    { key: 'price', header: 'Price (LKR)', align: 'end', render: (p) => formatAmount(p.sellingPrice) },
    { key: 'range', header: 'Price range', align: 'end', render: (p) => p.minSellingPrice != null && p.minSellingPrice !== p.sellingPrice ? `${formatAmount(p.minSellingPrice)} – ${formatAmount(p.sellingPrice)}` : '—' },
    ...(isManager ? [
      { key: 'cost', header: 'Cost', align: 'end' as const, render: (p: ProductListItem) => formatAmount(p.costPrice) },
      { key: 'margin', header: 'Margin', align: 'end' as const, render: (p: ProductListItem) => p.marginPercent == null ? '—' : <Tag type={p.marginPercent < 5 ? 'red' : 'green'} size="sm">{p.marginPercent}%</Tag> },
    ] : []),
    { key: 'location', header: 'Location', render: (p) => p.shelfLocation ?? '—' },
    ...(isManager ? [{
      key: 'x', header: '', width: '7rem',
      render: (p: ProductListItem) => <RowActions name={p.name} onEdit={() => navigate(`/products/${p.id}/edit`)} onDelete={() => remove.ask(p)} />,
    }] : []),
  ]

  return (
    <>
      <PageHeader title="Products" description="All spare parts and lubricants in the shop"
        actions={<>
          <Button kind="tertiary" renderIcon={Download} onClick={() => download('/products/export', `products-${todayIso()}.csv`, { search: debounced, categoryId, brandId, stockStatus })}>Export</Button>
          <Button kind="tertiary" renderIcon={Printer} onClick={() => navigate('/products/labels')}>Print labels</Button>
          {isManager && <Button renderIcon={Add} onClick={() => navigate('/products/new')}>Register product</Button>}
        </>} />
      <div className="filter-bar">
        <Dropdown id="cat" titleText="Category" label="All categories" items={categoryItems} itemToString={(i) => i?.label ?? ''}
          selectedItem={categoryItems.find((c) => c.id === (categoryId ?? 0))} onChange={({ selectedItem }) => setFilter('categoryId', selectedItem?.id || undefined)} />
        <Dropdown id="brand" titleText="Brand" label="All brands" items={brandItems} itemToString={(i) => i?.name ?? ''}
          selectedItem={brandItems.find((b) => b.id === (brandId ?? 0))} onChange={({ selectedItem }) => setFilter('brandId', selectedItem?.id || undefined)} />
        <Dropdown id="stock" titleText="Stock" label="Any stock" items={stockItems} itemToString={(i) => i?.label ?? ''}
          selectedItem={stockItems.find((s) => s.id === (stockStatus ?? ''))} onChange={({ selectedItem }) => setFilter('stock', selectedItem?.id || undefined)} />
      </div>
      {products.error && <ErrorNotice error={products.error} />}
      {remove.modal}
      <SimpleTable columns={columns} rows={products.data?.items} rowKey={(p) => p.id} loading={products.isLoading}
        onRowClick={(p) => navigate(`/products/${p.id}`)} emptyText="No products match these filters."
        search={{ value: search, onChange: (v) => { setSearch(v); setPage(1) }, placeholder: 'Name, SKU, part number, barcode, 5W-30…' }}
        footer={products.data && <Pager page={page} pageSize={pageSize} total={products.data.total} onChange={(p, s) => { setPage(p); setPageSize(s) }} />} />
    </>
  )
}
