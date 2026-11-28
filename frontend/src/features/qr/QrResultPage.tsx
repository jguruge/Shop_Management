import { Button, InlineNotification, StructuredListBody, StructuredListCell, StructuredListRow, StructuredListWrapper, Tag, Tile } from '@carbon/react'
import { Edit, Printer, ShoppingCart, ArrowLeft } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { StatusTag } from '../../components/StatusTag'
import { ErrorNotice, PageLoading } from '../../components/States'
import { useAuthImage } from '../../components/useAuthImage'
import { openPdf } from '../../lib/api'
import { formatDate, formatMoney, formatNumber } from '../../lib/format'
import { productsApi } from '../products/api'
import { addToCart } from '../sales/cart'

// srs/06 §6.3: price card on top, full details below, filtered by role on the server
export default function QrResultPage() {
  const { code = '' } = useParams()
  const navigate = useNavigate()
  const { isManager } = useAuth()
  const scan = useQuery({ queryKey: ['scan', code], queryFn: () => productsApi.scan(code), retry: false })
  const photo = useAuthImage(scan.data?.hasPhoto ? `/products/${scan.data.productId}/photo` : null)

  if (scan.isLoading) return <PageLoading />
  if (scan.error) return (
    <div className="scan-result">
      <ErrorNotice error={scan.error} title="Product not found" />
      <Button kind="ghost" renderIcon={ArrowLeft} onClick={() => navigate('/scan')}>Scan again</Button>
    </div>
  )
  const s = scan.data!
  const d = s.details
  const perUnit = s.unitSymbol === 'L' ? ' / L' : ''

  return (
    <div className="scan-result">
      <Button kind="ghost" size="sm" renderIcon={ArrowLeft} onClick={() => navigate('/scan')}>Scan another</Button>
      {s.status !== 'Active' && <InlineNotification kind="warning" lowContrast hideCloseButton title={`${s.status} — cannot be sold`} />}
      <Tile className="scan-card">
        {photo && <img src={photo} alt="" className="scan-card__photo" />}
        <h2>{s.name}</h2>
        <p className="cell-sub">{s.sku}{d.brand && ` · ${d.brand}`}</p>
        <p className="scan-card__price">{formatMoney(s.sellingPrice)}{perUnit}</p>
        {!s.priceRange.isFixed && (
          <p className="scan-card__range">Sell between <strong>{formatMoney(s.priceRange.min)}</strong> and <strong>{formatMoney(s.priceRange.max)}</strong>{perUnit}</p>
        )}
        {s.priceRange.garage != null && <p className="scan-card__range">Garage price {formatMoney(s.priceRange.garage)}</p>}
        {d.sellUnits.length > 0 && (
          <div className="scan-card__units">
            {d.sellUnits.map((u) => (
              <p key={u.id}><strong>{u.label}</strong> {formatMoney(u.sellingPrice)}
                {u.minSellingPrice != null && u.minSellingPrice !== u.sellingPrice && <span className="cell-sub"> sell from {formatMoney(u.minSellingPrice)}</span>}</p>
            ))}
          </div>
        )}
        {s.costPrice != null && <p className="scan-card__cost">Cost {formatMoney(s.costPrice)} · margin {s.marginPercent ?? '—'}%</p>}
        <div className="scan-card__stock">
          <StatusTag status={s.stockStatus} size="md" />
          <span>{formatNumber(s.stockQuantity)} {s.unitSymbol} in stock</span>
          {s.shelfLocation && <Tag type="outline">{s.shelfLocation}</Tag>}
        </div>
        <div className="button-row">
          <Button renderIcon={ShoppingCart} disabled={s.status !== 'Active'} onClick={() => { addToCart(d); navigate('/pos') }}>Add to sale</Button>
          <Button kind="tertiary" renderIcon={Printer} onClick={() => openPdf('/labels', undefined, { items: [{ productId: s.productId, copies: 1 }] })}>Print label</Button>
          {isManager && <Button kind="ghost" renderIcon={Edit} onClick={() => navigate(`/products/${s.productId}/edit`)}>Edit</Button>}
        </div>
      </Tile>

      <StructuredListWrapper isCondensed aria-label="Product details">
        <StructuredListBody>
          {[
            ['Category', d.category], ['Type', d.productType], ['Barcode', d.barcode],
            ...d.attributes.filter((a) => a.value && a.showOnQr).map((a) => [a.name, `${a.value}${a.unit ? ` ${a.unit}` : ''}`]),
            ['Part numbers', d.partNumbers.map((n) => n.partNumber).join(', ')],
            ['Fits', d.vehicles.map((v) => v.label).join(', ')],
            ['Warranty', d.warrantyMonths != null ? `${d.warrantyMonths} months` : null],
            ['Last sold', d.recentSales[0] ? `${formatDate(d.recentSales[0].date)} at ${formatMoney(d.recentSales[0].unitPrice)}` : null],
          ].filter(([, v]) => v).map(([k, v]) => (
            <StructuredListRow key={k}>
              <StructuredListCell noWrap>{k}</StructuredListCell>
              <StructuredListCell>{v}</StructuredListCell>
            </StructuredListRow>
          ))}
        </StructuredListBody>
      </StructuredListWrapper>
      <p><Link to={`/products/${s.productId}`}>Stock movements and full history →</Link></p>
    </div>
  )
}
