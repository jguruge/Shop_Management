import { useState } from 'react'
import { Button, Checkbox, InlineNotification, Modal, NumberInput, Stack, Tag, TextInput } from '@carbon/react'
import { Printer, Undo, Close, Chat, DocumentPdf } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { BrandLetterhead } from '../../components/BrandLetterhead'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { StatusTag } from '../../components/StatusTag'
import { ErrorNotice, PageLoading } from '../../components/States'
import { errorMessage, get, openPdf } from '../../lib/api'
import type { AppSettings } from '../admin/api'
import { sendSlipOnWhatsApp } from './slip'
import { formatAmount, formatDate, formatDateTime, formatMoney, formatNumber, splitWords, todayIso } from '../../lib/format'
import { salesApi } from './api'
import { isFullyPaid } from './paid'

export default function SaleDetailPage() {
  const id = Number(useParams().id)
  const { isManager } = useAuth()
  const queryClient = useQueryClient()
  const sale = useQuery({ queryKey: ['sale', id], queryFn: () => salesApi.get(id) })
  const [voiding, setVoiding] = useState(false)
  const [reason, setReason] = useState('')
  const [returning, setReturning] = useState(false)
  const [returnQty, setReturnQty] = useState<Record<number, number>>({})
  const [restock, setRestock] = useState(true)
  const [message, setMessage] = useState<string | null>(null)
  const [slip, setSlip] = useState<{ open: boolean; mobile: string }>({ open: false, mobile: '' })
  const settings = useQuery({ queryKey: ['settings'], queryFn: () => get<AppSettings>('/settings'), staleTime: 300_000 })

  const done = () => {
    queryClient.invalidateQueries({ queryKey: ['sale', id] })
    queryClient.invalidateQueries({ queryKey: ['sales'] })
    queryClient.invalidateQueries({ queryKey: ['products'] })
  }
  const voidSale = useMutation({ mutationFn: () => salesApi.void(id, reason), onSuccess: () => { setVoiding(false); done() } })
  const returnSale = useMutation({
    mutationFn: () => salesApi.return(id, Object.entries(returnQty).filter(([, q]) => q > 0).map(([itemId, q]) => ({ saleItemId: Number(itemId), quantity: q, restock })), reason),
    onSuccess: (r) => {
      setReturning(false)
      setMessage(`${r.returnNo}: LKR ${formatAmount(r.amount)} returned — ${formatAmount(r.creditedToAccount)} taken off the customer's balance, ${formatAmount(r.cashRefund)} to refund in cash.`)
      done()
    },
  })

  if (sale.isLoading) return <PageLoading />
  if (sale.error || !sale.data) return <ErrorNotice error={sale.error} />
  const s = sale.data
  const laterPaid = Math.max(0, s.paidAmount - s.payments.reduce((sum, p) => sum + p.amount, 0))
  const isToday = s.saleDate && new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Colombo' }).format(new Date(s.saleDate)) === todayIso()

  return (
    <>
      <PageHeader title={<>{s.saleNo} <StatusTag status={s.status} size="md" /></>} crumbs={[{ label: 'Sales', to: '/sales' }]}
        description={`${formatDateTime(s.saleDate)} · ${s.seller}`}
        actions={<>
          <Button renderIcon={DocumentPdf} onClick={() => openPdf(`/sales/${id}/receipt.pdf`, { format: 'a4' })}>A5 invoice</Button>
          <Button kind="tertiary" renderIcon={Printer} onClick={() => openPdf(`/sales/${id}/receipt.pdf`)}>Print slip (80 mm)</Button>
          <Button kind="tertiary" renderIcon={Chat} onClick={() => setSlip({ open: true, mobile: s.customerMobile ?? '' })}>WhatsApp slip</Button>
          {isManager && s.status !== 'Voided' && s.status !== 'Returned' && <Button kind="tertiary" renderIcon={Undo} onClick={() => setReturning(true)}>Return items</Button>}
          {isManager && s.status === 'Completed' && isToday && <Button kind="danger--tertiary" renderIcon={Close} onClick={() => setVoiding(true)}>Void</Button>}
        </>} />
      {message && <InlineNotification kind="success" title={message} lowContrast onClose={() => setMessage(null)} />}
      {s.voidReason && <InlineNotification kind="error" title="Voided" subtitle={s.voidReason} lowContrast hideCloseButton />}
      {s.isFreeOfCharge && <InlineNotification kind="warning" title="Free of charge" subtitle={`Approved by ${s.approvedBy ?? '—'}. ${s.notes ?? ''}`} lowContrast hideCloseButton />}

      {/* The bill, laid out like the printed A5 invoice */}
      <article className="report-doc invoice-doc">
        {isFullyPaid(s) && <img src="/brand/paid-stamp.png" alt="Paid" className="paid-stamp" />}
        <BrandLetterhead shop={settings.data?.shop} />

        <div className="invoice-doc__head">
          <div>
            <h2 className="invoice-doc__title">INVOICE</h2>
            <span className="invoice-doc__underline" />
            <div className="tag-row">
              <StatusTag status={s.status} size="md" />
              {s.isFreeOfCharge && <Tag type="blue" size="md">Free of charge</Tag>}
              {s.balanceAmount > 0 && <Tag type="magenta" size="md">On credit</Tag>}
            </div>
          </div>
          <dl className="invoice-doc__facts">
            <dt>Invoice no.</dt><dd>{s.saleNo}</dd>
            <dt>Date</dt><dd>{formatDateTime(s.saleDate)}</dd>
            <dt>Served by</dt><dd>{s.seller}</dd>
            <dt>Payment</dt><dd>{s.isFreeOfCharge ? 'Free of charge' : s.balanceAmount <= 0 ? 'Paid in full' : s.paidAmount > 0 ? 'Part paid' : 'Credit'}</dd>
            {s.dueDate && s.balanceAmount > 0 && <><dt>Due date</dt><dd>{formatDate(s.dueDate)}</dd></>}
          </dl>
        </div>

        <div className="invoice-doc__billto">
          <div>
            <span>Bill to</span>
            <strong>{s.customerId ? <Link to={`/customers/${s.customerId}`}>{s.customerName}</Link> : 'Walk-in customer'}</strong>
            {s.customerMobile && <small>{s.customerMobile}</small>}
          </div>
          {s.vehicleNo && <div className="invoice-doc__vehicle"><span>Vehicle</span><strong>{s.vehicleNo}</strong></div>}
        </div>

        <SimpleTable rows={s.items} rowKey={(i) => i.id}
          columns={[
            { key: 'n', header: '#', width: '3rem', render: (i) => s.items.indexOf(i) + 1 },
            { key: 'p', header: 'Description', render: (i) => <>{i.productId !== null ? <Link to={`/products/${i.productId}`}>{i.productName}</Link> : i.productName}<div className="cell-sub">{i.sku || 'Manual item'}{i.approvedBy && ` · below minimum, approved by ${i.approvedBy}`}</div></> },
            { key: 'q', header: 'Qty', align: 'end', render: (i) => `${formatNumber(i.quantity)} ${i.unitLabel ?? i.unitSymbol ?? ''}` },
            { key: 'u', header: 'Unit price', align: 'end', render: (i) => formatAmount(i.unitPrice) },
            { key: 'd', header: 'Disc.', align: 'end', render: (i) => (i.discount ? formatAmount(i.discount) : '—') },
            { key: 't', header: 'Amount', align: 'end', render: (i) => <strong>{formatAmount(i.lineTotal)}</strong> },
            ...(s.items.some((i) => i.returnedQuantity) ? [{ key: 'r', header: 'Returned', align: 'end' as const, render: (i: (typeof s.items)[number]) => (i.returnedQuantity ? formatNumber(i.returnedQuantity) : '—') }] : []),
            ...(isManager ? [{ key: 'c', header: 'Unit cost', align: 'end' as const, render: (i: (typeof s.items)[number]) => <span className="text-muted-cost">{formatAmount(i.unitCost)}</span> }] : []),
          ]} />

        <div className="invoice-doc__bottom">
          <div className="invoice-doc__left">
            {(s.payments.length > 0 || laterPaid > 0) && (
              <div className="invoice-doc__payments">
                <span>Payments</span>
                {s.payments.map((p, n) => (
                  <div key={n}><span>{splitWords(p.method)}{p.chequeNo ? ` #${p.chequeNo}` : ''}{p.reference ? ` · ${p.reference}` : ''}</span><span>{formatAmount(p.amount)}</span></div>
                ))}
                {laterPaid > 0 && <div><span>Paid later (customer payments)</span><span>{formatAmount(laterPaid)}</span></div>}
              </div>
            )}
            {s.notes && <p className="invoice-doc__note"><strong>Note</strong> {s.notes}</p>}
            {(s.customerOutstanding ?? 0) > 0 && <p className="invoice-doc__outstanding">Total outstanding on this customer's account: {formatMoney(s.customerOutstanding!)}</p>}
            {s.grossProfit != null && <p className="invoice-doc__profit">Gross profit on this bill: <strong>{formatMoney(s.grossProfit)}</strong> <small>(managers only)</small></p>}
          </div>
          <div className="invoice-doc__totals">
            <div><span>Subtotal</span><span>{formatAmount(s.subtotal)}</span></div>
            {s.discount > 0 && <div><span>Bill discount</span><span>-{formatAmount(s.discount)}</span></div>}
            <div className="invoice-doc__grand"><span>TOTAL (LKR)</span><strong>{formatAmount(s.total)}</strong></div>
            <div><span>Paid to date</span><span>{formatAmount(s.paidAmount)}</span></div>
            {s.returnedAmount > 0 && <div><span>Returned</span><span>-{formatAmount(s.returnedAmount)}</span></div>}
            {s.balanceAmount > 0 && <div className="invoice-doc__due"><span>BALANCE DUE</span><strong>{formatAmount(s.balanceAmount)}</strong></div>}
          </div>
        </div>

        <footer className="invoice-doc__band">
          <span>{settings.data?.shop.receiptFooter}</span>
          {settings.data?.shop.phone && <strong>Tel {settings.data.shop.phone}</strong>}
        </footer>
      </article>

      <Modal open={slip.open} modalHeading="Send slip on WhatsApp" primaryButtonText="Send" secondaryButtonText="Cancel"
        primaryButtonDisabled={slip.mobile.replace(/\D/g, '').length < 9}
        onRequestClose={() => setSlip({ ...slip, open: false })}
        onRequestSubmit={async () => {
          try {
            const how = await sendSlipOnWhatsApp(s, slip.mobile, settings.data?.shop.name ?? 'Shop')
            setMessage(how === 'shared' ? 'Slip shared.' : 'Slip PDF saved and WhatsApp opened.')
          } catch (e) { setMessage(errorMessage(e)) }
          setSlip({ ...slip, open: false })
        }}>
        <TextInput id="slip-mobile" labelText="WhatsApp number" placeholder="07X XXX XXXX" value={slip.mobile} onChange={(e) => setSlip({ ...slip, mobile: e.target.value })} />
        <p className="form-hint">On a phone the PDF slip is shared directly; on a computer the PDF is saved and WhatsApp opens with the bill as a message.</p>
      </Modal>

      <Modal open={voiding} danger modalHeading={`Void ${s.saleNo}?`} primaryButtonText="Void sale" secondaryButtonText="Cancel"
        primaryButtonDisabled={reason.length < 3 || voidSale.isPending} onRequestClose={() => setVoiding(false)} onRequestSubmit={() => voidSale.mutate()}>
        <Stack gap={5}>
          <p>Stock is returned and any credit on this sale is cancelled.</p>
          {voidSale.error && <InlineNotification kind="error" title="Not voided" subtitle={errorMessage(voidSale.error)} lowContrast hideCloseButton />}
          <TextInput id="reason" labelText="Reason *" value={reason} onChange={(e) => setReason(e.target.value)} />
        </Stack>
      </Modal>

      <Modal open={returning} modalHeading="Return items" primaryButtonText="Process return" secondaryButtonText="Cancel"
        primaryButtonDisabled={returnSale.isPending || !Object.values(returnQty).some((q) => q > 0)} onRequestClose={() => setReturning(false)} onRequestSubmit={() => returnSale.mutate()}>
        <Stack gap={5}>
          {returnSale.error && <InlineNotification kind="error" title="Not processed" subtitle={errorMessage(returnSale.error)} lowContrast hideCloseButton />}
          {s.items.filter((i) => i.quantity > i.returnedQuantity).map((i) => (
            <NumberInput key={i.id} id={`r-${i.id}`} label={`${i.productName} (max ${formatNumber(i.quantity - i.returnedQuantity)})`} min={0}
              max={i.quantity - i.returnedQuantity} value={returnQty[i.id] ?? 0} onChange={(_e, { value }) => setReturnQty((r) => ({ ...r, [i.id]: Number(value) || 0 }))} />
          ))}
          <Checkbox id="restock" labelText="Put back into stock (untick for damaged items)" checked={restock} onChange={(_e, { checked }) => setRestock(checked)} />
          <TextInput id="rreason" labelText="Reason" value={reason} onChange={(e) => setReason(e.target.value)} />
          <p className="form-hint">Returned value first reduces what the customer owes on this sale; the rest is refunded in cash.</p>
        </Stack>
      </Modal>
    </>
  )
}
