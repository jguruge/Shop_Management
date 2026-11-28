import { useRef, useState } from 'react'
import {
  Button, Column, Grid, InlineNotification, OverflowMenu, OverflowMenuItem, StructuredListBody, StructuredListCell,
  StructuredListRow, StructuredListWrapper, Tab, TabList, TabPanel, TabPanels, Tabs, Tag, Tile,
} from '@carbon/react'
import { Edit, Printer, ShoppingCart } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { StatusTag } from '../../components/StatusTag'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { ErrorNotice, PageLoading } from '../../components/States'
import { useAuthImage } from '../../components/useAuthImage'
import { errorMessage, openPdf } from '../../lib/api'
import { formatDate, formatDateTime, formatMoney, formatNumber, splitWords } from '../../lib/format'
import { AdjustStockModal } from '../inventory/AdjustStockModal'
import { inventoryApi } from '../inventory/api'
import { FilterCard } from './FilterPicker'
import { productsApi } from './api'
import { addToCart } from '../sales/cart'
import { ProfitTable } from './PricingSection'

export default function ProductDetailPage() {
  const id = Number(useParams().id)
  const navigate = useNavigate()
  const location = useLocation()
  const queryClient = useQueryClient()
  const { isManager } = useAuth()
  const [adjusting, setAdjusting] = useState(false)
  const [message, setMessage] = useState<string | null>((location.state as { created?: boolean } | null)?.created ? 'Product registered. Print its label now?' : null)
  const fileInput = useRef<HTMLInputElement>(null)

  const product = useQuery({ queryKey: ['product', id], queryFn: () => productsApi.get(id) })
  const movements = useQuery({ queryKey: ['movements', { productId: id }], queryFn: () => inventoryApi.movements({ productId: id, pageSize: 50 }) })
  const history = useQuery({ queryKey: ['priceHistory', id], queryFn: () => productsApi.priceHistory(id) })
  const qr = useAuthImage(product.data ? `/products/${id}/qr.png?size=8` : null, product.data?.qrCode)
  const photo = useAuthImage(product.data?.hasPhoto ? `/products/${id}/photo` : null, product.dataUpdatedAt)

  const refresh = () => queryClient.invalidateQueries({ queryKey: ['product', id] })
  const action = useMutation({
    mutationFn: async (kind: 'clone' | 'activate' | 'deactivate' | 'regenerate') => {
      if (kind === 'clone') return navigate(`/products/${(await productsApi.clone(id)).id}/edit`)
      if (kind === 'activate') await productsApi.setStatus(id, 'Active')
      if (kind === 'deactivate') await productsApi.setStatus(id, 'Inactive')
      if (kind === 'regenerate') await productsApi.regenerateQr(id)
      refresh()
    },
    onError: (e) => setMessage(errorMessage(e)),
  })
  const removeProduct = useConfirmDelete<{ id: number; name: string }>({ what: 'product', name: (x) => x.name, remove: (x) => productsApi.remove(x.id),
    invalidate: ['products'], onDeleted: () => navigate('/products'),
    note: 'A product registered by mistake can be deleted together with its opening stock. Once it has been sold or purchased, mark it inactive instead.' })
  const photoUpload = useMutation({ mutationFn: (file: File) => productsApi.uploadPhoto(id, file), onSuccess: refresh, onError: (e) => setMessage(errorMessage(e)) })

  if (product.isLoading) return <PageLoading />
  if (product.error || !product.data) return <ErrorNotice error={product.error} />
  const p = product.data
  const printLabel = () => openPdf('/labels', undefined, { items: [{ productId: id, copies: 1 }], size: '50x30' })

  return (
    <>
      <PageHeader title={<>{p.name} <StatusTag status={p.status} size="md" /></>} crumbs={[{ label: 'Products', to: '/products' }]}
        description={[p.sku, p.brand, p.category, p.productType].filter(Boolean).join(' · ')}
        actions={<>
          <Button kind="tertiary" renderIcon={ShoppingCart} disabled={p.status !== 'Active'} onClick={() => { addToCart(p); navigate('/pos') }}>Add to sale</Button>
          <Button kind="tertiary" renderIcon={Printer} onClick={printLabel}>Print label</Button>
          {isManager && <Button renderIcon={Edit} onClick={() => navigate(`/products/${id}/edit`)}>Edit</Button>}
          {isManager && (
            <OverflowMenu flipped aria-label="More actions">
              <OverflowMenuItem itemText="Adjust stock" onClick={() => setAdjusting(true)} />
              <OverflowMenuItem itemText="Upload photo" onClick={() => fileInput.current?.click()} />
              <OverflowMenuItem itemText="Clone product" onClick={() => action.mutate('clone')} />
              <OverflowMenuItem itemText="Regenerate QR code" onClick={() => action.mutate('regenerate')} />
              {p.status === 'Active'
                ? <OverflowMenuItem itemText="Deactivate" onClick={() => action.mutate('deactivate')} />
                : <OverflowMenuItem itemText="Activate" onClick={() => action.mutate('activate')} />}
              <OverflowMenuItem itemText="Delete product" isDelete hasDivider onClick={() => removeProduct.ask({ id: p.id, name: p.name })} />
            </OverflowMenu>
          )}
        </>} />
      {removeProduct.modal}
      <input ref={fileInput} type="file" accept="image/jpeg,image/png,image/webp" hidden onChange={(e) => e.target.files?.[0] && photoUpload.mutate(e.target.files[0])} />
      {message && <InlineNotification kind="info" title={message} lowContrast onClose={() => setMessage(null)} />}

      <Grid narrow className="detail-grid">
        <Column sm={4} md={8} lg={11}>
          <Tile className="price-card">
            <div>
              <p className="price-card__label">Selling price</p>
              <p className="price-card__price">{formatMoney(p.sellingPrice)}{p.unitSymbol === 'L' && <small> / L</small>}</p>
              {!p.priceRange.isFixed && <p className="price-card__range">Price range {formatMoney(p.priceRange.min)} – {formatMoney(p.priceRange.max)}</p>}
              {p.garagePrice != null && <p className="price-card__range">Garage price {formatMoney(p.garagePrice)}</p>}
              {p.costPrice != null && <p className="price-card__cost">Cost {formatMoney(p.costPrice)} · margin {p.marginPercent ?? '—'}%</p>}
              {p.sellUnits.map((u) => (
                <p key={u.id} className="price-card__range">
                  <strong>{u.label}</strong>: {formatMoney(u.sellingPrice)}{u.minSellingPrice != null && u.minSellingPrice !== u.sellingPrice && ` (min ${formatMoney(u.minSellingPrice)})`}
                </p>
              ))}
            </div>
            <div className="price-card__stock">
              <p className="price-card__label">Stock</p>
              <p className="price-card__price">{formatNumber(p.stockQuantity)} <small>{p.unitSymbol}</small></p>
              <StatusTag status={p.stockStatus} />
              {p.shelfLocation && <p className="price-card__range">Location: {p.shelfLocation}</p>}
            </div>
          </Tile>

          {p.filter && <Tile className="profit-tile"><FilterCard item={p.filter} /></Tile>}

          {p.costPrice != null && (
            <Tile className="profit-tile">
              <h4 className="modal-section">Profit</h4>
              <ProfitTable mainLabel={p.unitSymbol ?? 'unit'} costPrice={p.costPrice} sellingPrice={p.sellingPrice} minSellingPrice={p.minSellingPrice}
                sellUnits={p.sellUnits} stockQty={Math.max(p.stockQuantity, 0)} stockLabel="current stock" emptyHint="Profit on stock appears when this product has stock." />
            </Tile>
          )}

          <Tabs>
            <TabList aria-label="Product details">
              <Tab>Details</Tab>
              <Tab>Stock movements</Tab>
              <Tab>Price history</Tab>
              <Tab>Sales</Tab>
            </TabList>
            <TabPanels>
              <TabPanel>
                <StructuredListWrapper isCondensed aria-label="Attributes">
                  <StructuredListBody>
                    {p.attributes.filter((a) => a.value).map((a) => (
                      <StructuredListRow key={a.attributeId}>
                        <StructuredListCell noWrap>{a.name}{!a.isActive && ' (old)'}</StructuredListCell>
                        <StructuredListCell>{a.value}{a.unit ? ` ${a.unit}` : ''}</StructuredListCell>
                      </StructuredListRow>
                    ))}
                    {p.supplier && <StructuredListRow><StructuredListCell>Supplier</StructuredListCell><StructuredListCell>{isManager && p.supplierId ? <Link to={`/purchasing/suppliers/${p.supplierId}`}>{p.supplier}</Link> : p.supplier}</StructuredListCell></StructuredListRow>}
                    {p.barcode && <StructuredListRow><StructuredListCell>Barcode</StructuredListCell><StructuredListCell>{p.barcode}</StructuredListCell></StructuredListRow>}
                    {p.purchaseUnitName && <StructuredListRow><StructuredListCell>Bought in</StructuredListCell><StructuredListCell>{p.purchaseUnitName} of {p.purchaseUnitFactor} {p.unitSymbol}</StructuredListCell></StructuredListRow>}
                    {p.warrantyMonths != null && <StructuredListRow><StructuredListCell>Warranty</StructuredListCell><StructuredListCell>{p.warrantyMonths} months</StructuredListCell></StructuredListRow>}
                    {p.lastPurchase && <StructuredListRow><StructuredListCell>Last purchase</StructuredListCell><StructuredListCell>{p.lastPurchase.supplier} · {formatDate(p.lastPurchase.date)} · {p.lastPurchase.invoiceNo}{p.lastPurchase.unitCost != null && ` · ${formatMoney(p.lastPurchase.unitCost)}`}</StructuredListCell></StructuredListRow>}
                  </StructuredListBody>
                </StructuredListWrapper>
                {p.partNumbers.length > 0 && <div className="tag-row"><strong>Part numbers:</strong> {p.partNumbers.map((n) => <Tag key={n.partNumber} type={n.kind === 'Oem' ? 'blue' : 'gray'}>{n.partNumber}</Tag>)}</div>}
                {p.vehicles.length > 0 && <div className="tag-row"><strong>Fits:</strong> {p.vehicles.map((v) => <Tag key={v.id} type="teal">{v.label}</Tag>)}</div>}
                {p.description && <p className="detail-text">{p.description}</p>}
              </TabPanel>
              <TabPanel>
                <SimpleTable size="sm" rows={movements.data?.items} loading={movements.isLoading} rowKey={(m) => m.id}
                  columns={[
                    { key: 'date', header: 'Date', render: (m) => formatDateTime(m.occurredAt) },
                    { key: 'type', header: 'Type', render: (m) => splitWords(m.type) + (m.reason ? ` · ${splitWords(m.reason)}` : '') },
                    { key: 'qty', header: 'In / out', align: 'end', render: (m) => <span className={m.quantity < 0 ? 'text-negative' : 'text-positive'}>{m.quantity > 0 ? '+' : ''}{formatNumber(m.quantity)}</span> },
                    { key: 'bal', header: 'Balance', align: 'end', render: (m) => formatNumber(m.balanceAfter) },
                    { key: 'ref', header: 'Reference', render: (m) => m.referenceNo ?? '—' },
                    { key: 'by', header: 'By', render: (m) => m.createdBy ?? '—' },
                  ]} />
              </TabPanel>
              <TabPanel>
                <SimpleTable size="sm" rows={history.data} loading={history.isLoading} rowKey={(h) => h.changedAt + h.field}
                  columns={[
                    { key: 'date', header: 'Date', render: (h) => formatDateTime(h.changedAt) },
                    { key: 'field', header: 'Price', render: (h) => h.field },
                    { key: 'old', header: 'Old', align: 'end', render: (h) => formatMoney(h.oldValue) },
                    { key: 'new', header: 'New', align: 'end', render: (h) => formatMoney(h.newValue) },
                    { key: 'reason', header: 'Reason', render: (h) => h.reason ?? '—' },
                    { key: 'by', header: 'By', render: (h) => h.changedBy ?? '—' },
                  ]} />
              </TabPanel>
              <TabPanel>
                <SimpleTable size="sm" rows={p.recentSales} rowKey={(s) => s.saleId} onRowClick={(s) => navigate(`/sales/${s.saleId}`)} emptyText="Not sold yet."
                  columns={[
                    { key: 'no', header: 'Sale', render: (s) => s.saleNo },
                    { key: 'date', header: 'Date', render: (s) => formatDateTime(s.date) },
                    { key: 'cust', header: 'Customer', render: (s) => s.customer ?? 'Walk-in' },
                    { key: 'qty', header: 'Qty', align: 'end', render: (s) => formatNumber(s.quantity) },
                    { key: 'price', header: 'Price', align: 'end', render: (s) => formatMoney(s.unitPrice) },
                  ]} />
              </TabPanel>
            </TabPanels>
          </Tabs>
        </Column>
        <Column sm={4} md={8} lg={5}>
          <Tile className="qr-tile">
            {qr && <img src={qr} alt={`QR code ${p.qrCode}`} />}
            <p><code>{p.qrCode}</code></p>
            <p className="cell-sub"><Link to={`/p/${p.qrCode}`}>Open scan view</Link></p>
          </Tile>
          {photo && <Tile className="photo-tile"><img src={photo} alt={p.name} /></Tile>}
        </Column>
      </Grid>
      {adjusting && <AdjustStockModal open onClose={() => setAdjusting(false)} productId={id} productName={p.name} stock={p.stockQuantity} />}
    </>
  )
}
