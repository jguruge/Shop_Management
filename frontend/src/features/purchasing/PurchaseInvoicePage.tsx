import { useEffect, useMemo, useState } from 'react'
import {
  Button, ComboBox, DatePicker, DatePickerInput, InlineLoading, InlineNotification, Modal, NumberInput, Select, SelectItem,
  Stack, Table, TableBody, TableCell, TableHead, TableHeader, TableRow, Tag, TextInput, Tile, Toggle,
} from '@carbon/react'
import { Add, CheckmarkFilled, Printer, Save, TrashCan, WarningAltFilled, ZoomIn, ZoomOut, Renew } from '@carbon/icons-react'
import { useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { PageHeader } from '../../components/PageHeader'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { SimpleTable } from '../../components/SimpleTable'
import { StatusTag } from '../../components/StatusTag'
import { ErrorNotice, PageLoading } from '../../components/States'
import { useAuthImage } from '../../components/useAuthImage'
import { errorMessage, openPdf } from '../../lib/api'
import { formatAmount, formatDate, formatMoney, formatNumber, todayIso } from '../../lib/format'
import { catalogApi } from '../catalog/api'
import { ProductPicker, type PickedProduct } from '../products/ProductPicker'
import { productsApi, type ProductDetail } from '../products/api'
import { SupplierModal } from './SuppliersPage'
import { purchasingApi, type FieldState, type InvoiceDetail, type OcrReview, type PaymentType, type PriceReviewItem, type SaveInvoice } from './api'

// How a line's quantity is counted for the chosen product: in its purchase pack (e.g. Drum of 210 L) or its own unit (pcs, L)
function lineUnit(p: ProductDetail | undefined) {
  if (!p) return null
  const unit = p.unitSymbol ?? p.unit ?? 'unit'
  if (p.purchaseUnitName && p.purchaseUnitFactor && p.purchaseUnitFactor !== 1)
    return { qty: `${p.purchaseUnitName} (${formatNumber(p.purchaseUnitFactor)} ${unit})`, per: p.purchaseUnitName.toLowerCase(), unit, factor: p.purchaseUnitFactor }
  return { qty: unit, per: unit, unit, factor: null }
}

interface FormLine {
  key: string
  product: PickedProduct | null
  supplierItemCode: string
  supplierDescription: string
  packQty: number
  packUnitCode: string
  litres: number | null
  unitFactor: number | null
  ratePerPack: number
  discount: number
  printedLineTotal: number | null
  suggestions: PickedProduct[]
  state?: FieldState
  note?: string | null
  matchedBy?: string | null
}

interface Header {
  supplierId: number | null
  supplierInvoiceNo: string
  invoiceDate: string
  supplyDate: string | null
  dueDate: string | null
  supplierOrderNo: string
  placeOfSupply: string
  deliveryMode: string
  paymentType: PaymentType
  discount: number
  tax: number
  otherCharges: number
  printedGrandTotal: number | null
  notes: string
}

const newLine = (): FormLine => ({
  key: crypto.randomUUID(), product: null, supplierItemCode: '', supplierDescription: '', packQty: 1, packUnitCode: '', litres: null,
  unitFactor: null, ratePerPack: 0, discount: 0, printedLineTotal: null, suggestions: [],
})

const blankHeader: Header = {
  supplierId: null, supplierInvoiceNo: '', invoiceDate: todayIso(), supplyDate: null, dueDate: null, supplierOrderNo: '', placeOfSupply: '',
  deliveryMode: '', paymentType: 'Credit', discount: 0, tax: 0, otherCharges: 0, printedGrandTotal: null, notes: '',
}

const fieldProps = (state?: FieldState, note?: string | null) =>
  state === 'Missing' ? { invalid: true, invalidText: note ?? 'Required — check the image' }
  : state === 'Check' ? { warn: true, warnText: note ?? 'Please check this value' } : {}

export default function PurchaseInvoicePage() {
  const { id } = useParams()
  const invoiceId = id && id !== 'new' ? Number(id) : null
  const [params] = useSearchParams()
  const docId = params.get('doc') ? Number(params.get('doc')) : null
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { isAdmin } = useAuth()

  const [header, setHeader] = useState<Header>(blankHeader)
  const [lines, setLines] = useState<FormLine[]>([newLine()])
  const [documentIds, setDocumentIds] = useState<number[]>(docId ? [docId] : [])
  const [source, setSource] = useState<'Manual' | 'Ocr'>(docId ? 'Ocr' : 'Manual')
  const [moreFields, setMoreFields] = useState(false)
  const [prefilled, setPrefilled] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [newSupplier, setNewSupplier] = useState(false)
  const [quickCreate, setQuickCreate] = useState<FormLine | null>(null)
  const [priceReview, setPriceReview] = useState<PriceReviewItem[] | null>(null)
  const [zoom, setZoom] = useState(1)

  const existing = useQuery({ queryKey: ['purchaseInvoice', invoiceId], queryFn: () => purchasingApi.invoice(invoiceId!), enabled: !!invoiceId })
  const viewDocId = docId ?? existing.data?.documents[0]?.id ?? null
  const review = useQuery({
    queryKey: ['ocrReview', viewDocId],
    queryFn: () => purchasingApi.review(viewDocId!),
    enabled: !!viewDocId,
    refetchInterval: (q) => (q.state.data && ['Pending', 'Processing'].includes(q.state.data.status) ? 2000 : false),
  })
  const suppliers = useQuery({ queryKey: ['suppliers', ''], queryFn: () => purchasingApi.suppliers() })
  const imageUrl = useAuthImage(viewDocId ? `/purchase-invoices/documents/${viewDocId}/file` : null)
  const docType = existing.data?.documents[0]?.contentType ?? (review.data ? 'image' : 'image')

  // Load an existing draft into the form
  useEffect(() => {
    const inv = existing.data
    if (!inv || inv.status !== 'Draft') return
    setHeader({
      supplierId: inv.supplierId, supplierInvoiceNo: inv.supplierInvoiceNo, invoiceDate: inv.invoiceDate, supplyDate: inv.supplyDate,
      dueDate: inv.dueDate, supplierOrderNo: inv.supplierOrderNo ?? '', placeOfSupply: inv.placeOfSupply ?? '', deliveryMode: inv.deliveryMode ?? '',
      paymentType: inv.paymentType, discount: inv.discount, tax: inv.tax, otherCharges: inv.otherCharges, printedGrandTotal: inv.printedGrandTotal, notes: inv.notes ?? '',
    })
    setLines(inv.lines.map((l) => ({
      key: String(l.id), product: l.productId ? { id: l.productId, name: l.productName!, sku: l.productSku!, unit: l.unitSymbol } : null,
      supplierItemCode: l.supplierItemCode ?? '', supplierDescription: l.supplierDescription ?? '', packQty: l.packQty, packUnitCode: l.packUnitCode ?? '',
      litres: l.litres, unitFactor: l.unitFactor, ratePerPack: l.ratePerPack, discount: l.discount, printedLineTotal: l.lineTotal, suggestions: [],
    })))
    setDocumentIds(inv.documents.map((d) => d.id))
    setSource(inv.source)
    setPrefilled(true)
  }, [existing.data])

  // FR-OCR-10..24: prefill from the OCR result once it is ready
  useEffect(() => {
    const r = review.data
    if (!r || prefilled || invoiceId || r.status !== 'Done') return
    applyReview(r)
    setPrefilled(true)
  }, [review.data, prefilled, invoiceId])

  function applyReview(r: OcrReview) {
    setHeader((h) => ({
      ...h,
      supplierId: r.supplier?.supplierId ?? null,
      supplierInvoiceNo: r.invoiceNo ?? '',
      invoiceDate: r.invoiceDate ?? h.invoiceDate,
      supplyDate: r.supplyDate,
      dueDate: r.dueDate,
      supplierOrderNo: r.orderNo ?? '',
      placeOfSupply: r.placeOfSupply ?? '',
      deliveryMode: r.modeOfDelivery ?? '',
      paymentType: r.paymentType,
      discount: r.discount ?? 0,
      tax: r.tax ?? 0,
      otherCharges: r.otherCharges ?? 0,
      printedGrandTotal: r.grandTotal,
    }))
    setLines(r.lines.length === 0 ? [newLine()] : r.lines.map((l) => {
      const suggestions = l.suggestions.map((s) => ({ id: s.productId, name: s.name, sku: s.sku, unit: s.unitSymbol }))
      const matched = l.productId ? suggestions.find((s) => s.id === l.productId) ?? { id: l.productId, name: `Product #${l.productId}`, sku: '' } : null
      return {
        key: crypto.randomUUID(), product: matched, supplierItemCode: l.supplierItemCode ?? '', supplierDescription: l.description ?? '',
        packQty: l.packQty ?? 1, packUnitCode: l.packUnitCode ?? '', litres: l.litres, unitFactor: l.unitFactor, ratePerPack: l.ratePerPack ?? 0,
        discount: l.discount ?? 0, printedLineTotal: l.printedLineTotal, suggestions, state: l.state, note: l.note, matchedBy: l.matchedBy,
      }
    }))
    setMoreFields(true)
  }

  // Names for lines matched by mapping (suggestions may not include them)
  useEffect(() => {
    lines.filter((l) => l.product && !l.product.sku).forEach((l) =>
      productsApi.get(l.product!.id).then((p) => setLines((all) => all.map((x) => (x.key === l.key ? { ...x, product: { id: p.id, name: p.name, sku: p.sku, unit: p.unitSymbol } } : x)))))
  }, [lines])

  const setH = <K extends keyof Header>(k: K, v: Header[K]) => setHeader((h) => ({ ...h, [k]: v }))
  const setLine = (key: string, patch: Partial<FormLine>) => setLines((all) => all.map((l) => (l.key === key ? { ...l, ...patch } : l)))

  // Units of the products chosen on the lines (cached product details)
  const productIds = [...new Set(lines.map((l) => l.product?.id).filter((id): id is number => !!id))]
  const productDetails = useQueries({ queries: productIds.map((id) => ({ queryKey: ['product', id], queryFn: () => productsApi.get(id), staleTime: 60_000 })) })
  const unitOf = (id: number | undefined) => lineUnit(productDetails.find((q) => q.data?.id === id)?.data)

  const lineTotal = (l: FormLine) => {
    const calc = Math.round((l.packQty * l.ratePerPack - l.discount) * 100) / 100
    return l.printedLineTotal != null && Math.abs(l.printedLineTotal - calc) <= 1 ? l.printedLineTotal : calc
  }
  const subtotal = lines.reduce((s, l) => s + lineTotal(l), 0)
  const grand = subtotal - header.discount + header.tax + header.otherCharges
  const totalMismatch = header.printedGrandTotal != null && Math.abs(header.printedGrandTotal - grand) > 1

  const payload = (): SaveInvoice => ({
    supplierId: header.supplierId ?? 0, supplierInvoiceNo: header.supplierInvoiceNo, invoiceDate: header.invoiceDate, supplyDate: header.supplyDate,
    dueDate: header.dueDate, supplierOrderNo: header.supplierOrderNo || null, placeOfSupply: header.placeOfSupply || null, deliveryMode: header.deliveryMode || null,
    paymentType: header.paymentType, discount: header.discount, tax: header.tax, otherCharges: header.otherCharges, printedGrandTotal: header.printedGrandTotal,
    notes: header.notes || null, source, documentIds,
    lines: lines.map((l) => ({
      productId: l.product?.id ?? null, supplierItemCode: l.supplierItemCode || null, supplierDescription: l.supplierDescription || null, packQty: l.packQty,
      packUnitCode: l.packUnitCode || null, litres: l.litres, unitFactor: l.unitFactor, ratePerPack: l.ratePerPack, discount: l.discount, printedLineTotal: l.printedLineTotal,
    })),
  })

  const save = useMutation({
    mutationFn: async (post: boolean) => {
      const saved = await purchasingApi.saveInvoice(invoiceId, payload())
      if (!post) return { saved, posted: null }
      return { saved, posted: await purchasingApi.post(saved.id) }
    },
    onSuccess: ({ saved, posted }) => {
      queryClient.invalidateQueries({ queryKey: ['purchaseInvoices'] })
      queryClient.invalidateQueries({ queryKey: ['purchaseInvoice', saved.id] })
      queryClient.invalidateQueries({ queryKey: ['products'] })
      if (posted?.priceReview.length) setPriceReview(posted.priceReview)
      if (!invoiceId) navigate(`/purchasing/invoices/${saved.id}`, { replace: true })
    },
    onError: (e) => setError(errorMessage(e)),
  })
  const unpost = useMutation({ mutationFn: () => purchasingApi.unpost(invoiceId!), onSuccess: () => queryClient.invalidateQueries({ queryKey: ['purchaseInvoice', invoiceId] }), onError: (e) => setError(errorMessage(e)) })
  const remove = useConfirmDelete<number>({ what: 'draft invoice', name: () => `Draft ${existing.data?.supplierInvoiceNo ?? ''}`.trim(),
    remove: (id) => purchasingApi.deleteDraft(id), invalidate: ['purchaseInvoices'], onDeleted: () => navigate('/purchasing/invoices') })

  const r = review.data
  const ocrBusy = !!r && ['Pending', 'Processing'].includes(r.status)
  const field = (key: string) => (r?.status === 'Done' ? fieldProps(r.fields[key]?.state, r.fields[key]?.note) : {})
  const selectedSupplier = suppliers.data?.find((s) => s.id === header.supplierId) ?? null
  const supplierInitial = useMemo(() => ({ name: r?.supplier?.name ?? '', phone: r?.supplier?.phone ?? '', email: r?.supplier?.email ?? '', vatNo: r?.supplier?.vatNo ?? '', address: r?.supplier?.address ?? '' }), [r])

  if (invoiceId && existing.isLoading) return <PageLoading />
  if (existing.error) return <ErrorNotice error={existing.error} />
  if (existing.data && existing.data.status !== 'Draft') return <PostedInvoice invoice={existing.data} imageUrl={imageUrl} isAdmin={isAdmin} onUnpost={() => unpost.mutate()} error={error} priceReview={priceReview} onCloseReview={() => setPriceReview(null)} />

  const required = !moreFields
  return (
    <>
      <PageHeader title={invoiceId ? `Draft ${existing.data?.supplierInvoiceNo}` : source === 'Ocr' ? 'Review scanned invoice' : 'Enter purchase invoice'}
        crumbs={[{ label: 'Purchase invoices', to: '/purchasing/invoices' }]}
        actions={invoiceId ? <Button kind="danger--ghost" renderIcon={TrashCan} onClick={() => remove.ask(invoiceId)}>Delete draft</Button> : undefined} />
      {remove.modal}

      <div className={viewDocId ? 'invoice-split' : ''}>
        {viewDocId && (
          <aside className="invoice-split__image">
            <div className="button-row">
              <Button kind="ghost" size="sm" hasIconOnly renderIcon={ZoomOut} iconDescription="Zoom out" onClick={() => setZoom((z) => Math.max(0.5, z - 0.25))} />
              <Button kind="ghost" size="sm" hasIconOnly renderIcon={ZoomIn} iconDescription="Zoom in" onClick={() => setZoom((z) => Math.min(3, z + 0.25))} />
            </div>
            <div className="invoice-image">
              {imageUrl && (docType.includes('pdf') ? <iframe src={imageUrl} title="Invoice" /> : <img src={imageUrl} alt="Invoice" style={{ width: `${zoom * 100}%` }} />)}
            </div>
          </aside>
        )}

        <div className="invoice-split__form">
          <Stack gap={5}>
            {ocrBusy && <Tile><InlineLoading description="Reading the invoice… this takes a few seconds." /></Tile>}
            {r?.status === 'Failed' && (
              <div>
                <InlineNotification kind="warning" lowContrast hideCloseButton title="Enter manually" subtitle={r.error ?? 'The invoice could not be read.'} />
                <Button kind="ghost" size="sm" renderIcon={Renew} onClick={() => purchasingApi.retryOcr(r.documentId).then(() => review.refetch())}>Try OCR again</Button>
              </div>
            )}
            {r?.status === 'Done' && r.warnings.length > 0 && (
              <InlineNotification kind="warning" lowContrast hideCloseButton title="Please check" subtitle={r.warnings.join(' • ')} />
            )}
            {r?.status === 'Done' && (
              <div className="check-list">
                {r.checks.map((c) => <Tag key={c.name} type={c.passed ? 'green' : 'red'} size="sm" title={c.message}>{c.passed ? '✓' : '✗'} {c.name}</Tag>)}
              </div>
            )}
            {error && <InlineNotification kind="error" title="Could not save" subtitle={error} lowContrast onClose={() => setError(null)} />}

            <Tile>
              <Stack gap={5}>
                <div className="inline-row">
                  <ComboBox id="supplier" titleText="Supplier *" items={suppliers.data ?? []} itemToString={(s) => s?.name ?? ''} selectedItem={selectedSupplier}
                    onChange={({ selectedItem }) => setH('supplierId', selectedItem?.id ?? null)} {...field('supplier')} />
                  {r?.supplier && !r.supplier.supplierId && <Button kind="tertiary" size="md" renderIcon={Add} onClick={() => setNewSupplier(true)}>Create “{r.supplier.name}”</Button>}
                </div>
                <div className="form-row">
                  <TextInput id="invNo" labelText="Supplier invoice no. *" value={header.supplierInvoiceNo} onChange={(e) => setH('supplierInvoiceNo', e.target.value)} {...field('invoiceNo')} />
                  <DatePicker datePickerType="single" dateFormat="Y-m-d" value={header.invoiceDate} onChange={(d: Date[]) => d[0] && setH('invoiceDate', d[0].toLocaleDateString('en-CA'))}>
                    <DatePickerInput id="invDate" labelText="Invoice date *" placeholder="yyyy-mm-dd" {...field('invoiceDate')} />
                  </DatePicker>
                  <Select id="ptype" labelText="Payment *" value={header.paymentType} onChange={(e) => setH('paymentType', e.target.value as PaymentType)}>
                    <SelectItem value="Credit" text="Credit (pay later)" /><SelectItem value="Cash" text="Paid now" />
                  </Select>
                  <NumberInput id="printed" label="Grand total on invoice *" hideSteppers allowEmpty value={header.printedGrandTotal ?? ''}
                    onChange={(_e, { value }) => setH('printedGrandTotal', value === '' ? null : Number(value))} {...field('grandTotal')} />
                </div>
                <Toggle id="more" size="sm" labelText="" labelA="Required fields only" labelB="All fields" toggled={moreFields} onToggle={setMoreFields} />
                {!required && (
                  <div className="form-row">
                    <DatePicker datePickerType="single" dateFormat="Y-m-d" value={header.dueDate ?? undefined} onChange={(d: Date[]) => setH('dueDate', d[0]?.toLocaleDateString('en-CA') ?? null)}>
                      <DatePickerInput id="due" labelText="Due date" placeholder="from supplier terms" />
                    </DatePicker>
                    <DatePicker datePickerType="single" dateFormat="Y-m-d" value={header.supplyDate ?? undefined} onChange={(d: Date[]) => setH('supplyDate', d[0]?.toLocaleDateString('en-CA') ?? null)}>
                      <DatePickerInput id="supply" labelText="Date of supply" placeholder="yyyy-mm-dd" />
                    </DatePicker>
                    <TextInput id="order" labelText="Supplier order no." value={header.supplierOrderNo} onChange={(e) => setH('supplierOrderNo', e.target.value)} />
                    <TextInput id="place" labelText="Place of supply" value={header.placeOfSupply} onChange={(e) => setH('placeOfSupply', e.target.value)} />
                    <TextInput id="mode" labelText="Mode of delivery" value={header.deliveryMode} onChange={(e) => setH('deliveryMode', e.target.value)} />
                    <NumberInput id="hdisc" label="Invoice discount" hideSteppers min={0} value={header.discount} onChange={(_e, { value }) => setH('discount', Number(value) || 0)} />
                    <NumberInput id="tax" label="VAT / tax" hideSteppers min={0} value={header.tax} onChange={(_e, { value }) => setH('tax', Number(value) || 0)} />
                    <NumberInput id="other" label="Other charges" hideSteppers min={0} value={header.otherCharges} onChange={(_e, { value }) => setH('otherCharges', Number(value) || 0)} />
                  </div>
                )}
                {r?.status === 'Done' && (r.purchaserName || r.ourCustomerCode) && (
                  <p className="form-hint">On invoice: purchaser “{r.purchaserName}”, customer code {r.ourCustomerCode ?? '—'}{r.amountInWords && ` · “${r.amountInWords}”`}</p>
                )}
              </Stack>
            </Tile>

            <Table size="sm" className="invoice-lines">
              <TableHead>
                <TableRow>
                  <TableHeader>Product *</TableHeader>
                  {!required && <TableHeader>Item code / description</TableHeader>}
                  <TableHeader className="cell-end">Qty *</TableHeader>
                  {!required && <TableHeader>Pack</TableHeader>}
                  {!required && <TableHeader className="cell-end">Litres</TableHeader>}
                  <TableHeader className="cell-end">Rate *</TableHeader>
                  {!required && <TableHeader className="cell-end">Discount</TableHeader>}
                  <TableHeader className="cell-end">Amount</TableHeader>
                  <TableHeader />
                </TableRow>
              </TableHead>
              <TableBody>
                {lines.map((l) => {
                  const unit = unitOf(l.product?.id)
                  const factor = l.unitFactor ?? (l.product?.unit === 'L' && l.litres && l.packQty ? l.litres / l.packQty : null) ?? unit?.factor ?? null
                  return (
                    <TableRow key={l.key}>
                      <TableCell className="line-product">
                        <ProductPicker id={`p-${l.key}`} label="" value={l.product} suggestions={l.suggestions} onChange={(p) => setLine(l.key, { product: p, state: p ? 'Ok' : l.state })}
                          warn={l.state === 'Check' && !!l.product} warnText={l.note ?? undefined} invalid={!l.product && l.state === 'Missing'} />
                        <div className="cell-sub">
                          {l.matchedBy && <Tag size="sm" type={l.matchedBy === 'Name match' ? 'magenta' : 'green'}>{l.matchedBy}</Tag>}
                          {!l.product && <Button kind="ghost" size="sm" onClick={() => setQuickCreate(l)}>+ New product</Button>}
                          {factor && factor !== 1 && l.packQty > 0 && <span> = {formatNumber(l.packQty * factor)} {unit?.unit ?? l.product?.unit} into stock @ {formatMoney(lineTotal(l) / (l.packQty * factor))} / {unit?.unit ?? l.product?.unit}</span>}
                        </div>
                      </TableCell>
                      {!required && (
                        <TableCell>
                          <TextInput id={`c-${l.key}`} labelText="" hideLabel size="sm" placeholder="Code" value={l.supplierItemCode} onChange={(e) => setLine(l.key, { supplierItemCode: e.target.value })} />
                          <TextInput id={`d-${l.key}`} labelText="" hideLabel size="sm" placeholder="Description as printed" value={l.supplierDescription} onChange={(e) => setLine(l.key, { supplierDescription: e.target.value })} />
                        </TableCell>
                      )}
                      <TableCell className="cell-end">
                        <NumberInput id={`q-${l.key}`} label="" hideLabel size="sm" hideSteppers min={0} value={l.packQty} onChange={(_e, { value }) => setLine(l.key, { packQty: Number(value) || 0 })} />
                        <span className="line-unit">{unit ? unit.qty : l.product ? '' : 'choose a product'}</span>
                      </TableCell>
                      {!required && <TableCell><TextInput id={`u-${l.key}`} labelText="" hideLabel size="sm" placeholder="DR, CN…" value={l.packUnitCode} onChange={(e) => setLine(l.key, { packUnitCode: e.target.value })} /></TableCell>}
                      {!required && <TableCell className="cell-end"><NumberInput id={`l-${l.key}`} label="" hideLabel size="sm" hideSteppers allowEmpty value={l.litres ?? ''} onChange={(_e, { value }) => setLine(l.key, { litres: value === '' ? null : Number(value) })} /></TableCell>}
                      <TableCell className="cell-end">
                        <NumberInput id={`r-${l.key}`} label="" hideLabel size="sm" hideSteppers min={0} value={l.ratePerPack} onChange={(_e, { value }) => setLine(l.key, { ratePerPack: Number(value) || 0 })} />
                        {unit && <span className="line-unit">LKR per {unit.per}</span>}
                      </TableCell>
                      {!required && <TableCell className="cell-end"><NumberInput id={`x-${l.key}`} label="" hideLabel size="sm" hideSteppers min={0} value={l.discount} onChange={(_e, { value }) => setLine(l.key, { discount: Number(value) || 0 })} /></TableCell>}
                      <TableCell className="cell-end"><strong>{formatAmount(lineTotal(l))}</strong></TableCell>
                      <TableCell><Button kind="ghost" size="sm" hasIconOnly renderIcon={TrashCan} iconDescription="Remove line" onClick={() => setLines((all) => all.filter((x) => x.key !== l.key))} /></TableCell>
                    </TableRow>
                  )
                })}
              </TableBody>
            </Table>
            <div className="button-row">
              <Button kind="ghost" size="sm" renderIcon={Add} onClick={() => setLines((all) => [...all, newLine()])}>Add line</Button>
            </div>

            <Tile className="invoice-totals">
              <div><span>Subtotal</span><span>{formatAmount(subtotal)}</span></div>
              {(header.discount > 0 || header.tax > 0 || header.otherCharges > 0) && <div><span>Discount / tax / charges</span><span>{formatAmount(-header.discount + header.tax + header.otherCharges)}</span></div>}
              <div className="pos__total"><span>Grand total</span><span>{formatMoney(grand)}</span></div>
              {totalMismatch && <p className="text-negative"><WarningAltFilled size={14} /> Printed total {formatMoney(header.printedGrandTotal)} differs from the lines.</p>}
            </Tile>

            <div className="button-row">
              <Button kind="secondary" renderIcon={Save} disabled={save.isPending || ocrBusy} onClick={() => save.mutate(false)}>Save draft</Button>
              <Button renderIcon={CheckmarkFilled} disabled={save.isPending || ocrBusy || lines.some((l) => !l.product) || !header.supplierId}
                onClick={() => save.mutate(true)}>{save.isPending ? 'Saving…' : 'Save & post (add stock)'}</Button>
            </div>
          </Stack>
        </div>
      </div>

      <SupplierModal open={newSupplier} initial={supplierInitial} onClose={() => setNewSupplier(false)}
        onSaved={(s) => { setNewSupplier(false); setH('supplierId', s.id); queryClient.invalidateQueries({ queryKey: ['suppliers'] }) }} />
      {quickCreate && <QuickProductModal supplierId={header.supplierId} line={quickCreate} onClose={() => setQuickCreate(null)}
        onCreated={(p) => { setLine(quickCreate.key, { product: p, state: 'Ok', matchedBy: 'New product' }); setQuickCreate(null) }} />}
      <PriceReviewModal items={priceReview} onClose={() => setPriceReview(null)} />
    </>
  )
}

// FR-OCR-23: quick-create a Draft product from an unmatched line
function QuickProductModal({ line, supplierId, onClose, onCreated }: { line: FormLine; supplierId: number | null; onClose: () => void; onCreated: (p: PickedProduct) => void }) {
  const units = useQuery({ queryKey: ['units'], queryFn: catalogApi.units })
  const litreUnit = line.litres ? 4 : 1
  const perUnit = line.litres && line.packQty ? line.litres / line.packQty : 1
  const [name, setName] = useState(line.supplierDescription.replace(/\(\d+\s*L[A-Z]*\)/i, '').trim())
  const [unitId, setUnitId] = useState(litreUnit)
  const [selling, setSelling] = useState(0)
  const cost = Math.round((line.ratePerPack / (unitId === 4 ? perUnit : 1)) * 100) / 100
  const create = useMutation({
    mutationFn: () => productsApi.save(null, {
      name, status: 'Draft', productTypeId: null, categoryId: null, brandId: null, supplierId, unitId, costPrice: cost, sellingPrice: selling, minSellingPrice: null,
      garagePrice: null, isTaxable: false, reorderLevel: 0, reorderQuantity: 0, attributes: {}, partNumbers: line.supplierItemCode ? [{ partNumber: line.supplierItemCode, kind: 'Alternative' }] : [],
      vehicleIds: [], sellUnits: [], purchaseUnitName: unitId === 4 && perUnit > 1 ? 'Pack' : null, purchaseUnitFactor: unitId === 4 && perUnit > 1 ? perUnit : null,
    }),
    onSuccess: (p) => onCreated({ id: p.id, name: p.name, sku: p.sku, unit: p.unitSymbol }),
  })
  return (
    <Modal open modalHeading="New product (draft)" primaryButtonText="Create" secondaryButtonText="Cancel" primaryButtonDisabled={!name || !supplierId || create.isPending}
      onRequestClose={onClose} onRequestSubmit={() => create.mutate()}>
      <Stack gap={5}>
        {create.error && <InlineNotification kind="error" title="Not created" subtitle={errorMessage(create.error)} lowContrast hideCloseButton />}
        {!supplierId && <InlineNotification kind="warning" title="Choose the supplier first" subtitle="Pick the invoice's supplier at the top; the new product is linked to it." lowContrast hideCloseButton />}
        <p className="form-hint">Saved as Draft; complete its type and attributes later. It becomes active when posted with a selling price.</p>
        <TextInput id="qn" labelText="Name" value={name} onChange={(e) => setName(e.target.value)} />
        <Select id="qu" labelText="Sold by" value={unitId} onChange={(e) => setUnitId(Number(e.target.value))}>
          {units.data?.map((u) => <SelectItem key={u.id} value={u.id} text={u.name} />)}
        </Select>
        <p>Cost per {units.data?.find((u) => u.id === unitId)?.name.toLowerCase() ?? 'unit'}: <strong>{formatMoney(cost)}</strong></p>
        <NumberInput id="qs" label="Selling price (optional)" hideSteppers min={0} value={selling} onChange={(_e, { value }) => setSelling(Number(value) || 0)} />
      </Stack>
    </Modal>
  )
}

function PriceReviewModal({ items, onClose }: { items: PriceReviewItem[] | null; onClose: () => void }) {
  const navigate = useNavigate()
  return (
    <Modal open={!!items?.length} passiveModal modalHeading="Price review after posting" onRequestClose={onClose}>
      <p className="form-hint">The new cost is above these products' prices. Update them so sellers don't sell at a loss.</p>
      <SimpleTable size="sm" rows={items ?? []} rowKey={(i) => i.productId} onRowClick={(i) => navigate(`/products/${i.productId}/edit`)}
        columns={[
          { key: 'n', header: 'Product', render: (i) => i.name },
          { key: 'c', header: 'New cost', align: 'end', render: (i) => formatAmount(i.newCost) },
          { key: 's', header: 'Selling', align: 'end', render: (i) => formatAmount(i.sellingPrice) },
          { key: 'm', header: 'Minimum', align: 'end', render: (i) => formatAmount(i.minSellingPrice) },
          { key: 'i', header: 'Issue', render: (i) => <span className="text-negative">{i.issue}</span> },
        ]} />
    </Modal>
  )
}

function PostedInvoice({ invoice: i, imageUrl, isAdmin, onUnpost, error, priceReview, onCloseReview }: {
  invoice: InvoiceDetail; imageUrl: string | null; isAdmin: boolean; onUnpost: () => void; error: string | null; priceReview: PriceReviewItem[] | null; onCloseReview: () => void
}) {
  const navigate = useNavigate()
  const printLabels = () => openPdf('/labels', undefined, { items: i.lines.filter((l) => l.productId).map((l) => ({ productId: l.productId, copies: Math.max(1, Math.ceil(l.packQty)) })) })
  return (
    <>
      <PageHeader title={<>{i.supplierInvoiceNo} <StatusTag status={i.status} size="md" /></>} crumbs={[{ label: 'Purchase invoices', to: '/purchasing/invoices' }]}
        description={`${i.supplierName} · ${formatDate(i.invoiceDate)}${i.postedAt ? ` · posted ${formatDate(i.postedAt)}` : ''}`}
        actions={<>
          <Button kind="tertiary" renderIcon={Printer} onClick={printLabels}>Print labels</Button>
          <Button kind="tertiary" onClick={() => navigate(`/purchasing/suppliers/${i.supplierId}`)}>Supplier</Button>
          {isAdmin && i.status === 'Posted' && <Button kind="danger--tertiary" onClick={onUnpost}>Unpost</Button>}
        </>} />
      {error && <InlineNotification kind="error" title={error} lowContrast hideCloseButton />}
      <div className={imageUrl ? 'invoice-split' : ''}>
        {imageUrl && <aside className="invoice-split__image"><div className="invoice-image"><img src={imageUrl} alt="Invoice" /></div></aside>}
        <div className="invoice-split__form">
          <div className="summary-tiles">
            <Tile><p className="kpi__label">Grand total</p><p className="kpi__value">{formatMoney(i.grandTotal)}</p></Tile>
            <Tile><p className="kpi__label">Paid</p><p className="kpi__value">{formatMoney(i.paidAmount)}</p></Tile>
            <Tile><p className="kpi__label">Balance</p><p className="kpi__value">{formatMoney(i.balance)}</p>{i.dueDate && <p className="cell-sub">due {formatDate(i.dueDate)}</p>}</Tile>
            {i.totalLitres != null && <Tile><p className="kpi__label">Litres</p><p className="kpi__value">{formatNumber(i.totalLitres)} L</p></Tile>}
          </div>
          <SimpleTable rows={i.lines} rowKey={(l) => l.id}
            columns={[
              { key: 'p', header: 'Product', render: (l) => <>{l.productName}<div className="cell-sub">{[l.supplierItemCode, l.supplierDescription].filter(Boolean).join(' · ')}</div></> },
              { key: 'q', header: 'Qty', align: 'end', render: (l) => `${formatNumber(l.packQty)} ${l.packUnitCode ?? ''}` },
              { key: 's', header: 'Stock added', align: 'end', render: (l) => `${formatNumber(l.stockQty)} ${l.unitSymbol ?? ''}` },
              { key: 'r', header: 'Rate', align: 'end', render: (l) => formatAmount(l.ratePerPack) },
              { key: 't', header: 'Amount', align: 'end', render: (l) => formatAmount(l.lineTotal) },
              { key: 'u', header: 'Unit cost', align: 'end', render: (l) => formatAmount(l.unitCost) },
            ]} />
        </div>
      </div>
      <PriceReviewModal items={priceReview} onClose={onCloseReview} />
    </>
  )
}
