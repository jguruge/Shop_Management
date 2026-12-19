import { useEffect, useState } from 'react'
import {
  Button, InlineNotification, Modal, NumberInput, PasswordInput, RadioButton, RadioButtonGroup, Select, SelectItem, Stack, Table,
  TableBody, TableCell, TableHead, TableHeader, TableRow, Tag, TextArea, TextInput, Tile, DatePicker, DatePickerInput,
} from '@carbon/react'
import { Add, Chat, CheckmarkFilled, Download, Pause, Printer, Subtract, TrashCan } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { QrScanner } from '../../components/QrScanner'
import { ApiError, errorMessage, get, openPdf } from '../../lib/api'
import { formatAmount, formatDate, formatMoney, formatNumber } from '../../lib/format'
import { codeFromScan } from '../../lib/scan'
import { paymentMethods, type PaymentMethod } from '../../lib/types'
import type { AppSettings } from '../admin/api'
import { CustomerSelect } from '../customers/CustomerSelect'
import { customersApi } from '../customers/api'
import { productsApi, type ProductDetail, type ProductListItem } from '../products/api'
import { ProductSearch } from './ProductSearch'
import { addManualLine, addToCart, changeLineUnit, clearCart, discardHeld, holdCart, resumeHeld, setCart, useCart, useHeldBills, type CartLine } from './cart'
import { salesApi, type PaymentInput, type SaleDetail } from './api'
import { isFullyPaid } from './paid'
import { sendSlipOnWhatsApp } from './slip'

type PayMode = 'full' | 'part' | 'credit' | 'free'
const methodLabel: Record<PaymentMethod, string> = { Cash: 'Cash', Card: 'Card', BankTransfer: 'Bank transfer', Cheque: 'Cheque' }
const approvalCodes = ['below_min_price', 'discount_limit', 'credit_blocked', 'free_of_charge']

export default function PosPage() {
  const cart = useCart()
  const held = useHeldBills()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { isManager } = useAuth()

  const [mode, setMode] = useState<PayMode>('full')
  const [payments, setPayments] = useState<PaymentInput[]>([{ method: 'Cash', amount: 0 }])
  const [partAmount, setPartAmount] = useState(0)
  const [partMethod, setPartMethod] = useState<PaymentMethod>('Cash')
  const [note, setNote] = useState('')
  const [tendered, setTendered] = useState<number | null>(null)
  const [scanning, setScanning] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [approval, setApproval] = useState<{ reason: string } | null>(null)
  const [pin, setPin] = useState('')
  const [completed, setCompleted] = useState<SaleDetail | null>(null)
  const [slipMobile, setSlipMobile] = useState('')
  const [slipStatus, setSlipStatus] = useState<string | null>(null)
  const [unitChoiceProduct, setUnitChoiceProduct] = useState<ProductDetail | null>(null)
  const [manual, setManual] = useState<{ name: string; unit: string; quantity: number; price: number } | null>(null)
  // How many of each selling unit are picked in the unit window, keyed by sell unit id ('main' = the main unit)
  const [unitQty, setUnitQty] = useState<Record<string, number>>({})
  // Bumped to put the cursor back in the product search (after a dialog closes)
  const [focusSignal, setFocusSignal] = useState(0)
  const refocus = () => setFocusSignal((n) => n + 1)

  const settings = useQuery({ queryKey: ['settings'], queryFn: () => get<AppSettings>('/settings'), staleTime: 300_000 })
  const customer = useQuery({ queryKey: ['customer', cart.customerId], queryFn: () => customersApi.get(cart.customerId!), enabled: !!cart.customerId })

  const subtotal = cart.lines.reduce((s, l) => s + l.quantity * l.unitPrice - l.discount, 0)
  const total = mode === 'free' ? 0 : Math.max(0, subtotal - cart.billDiscount)
  const paid = mode === 'full' ? payments.reduce((s, p) => s + (p.amount || 0), 0) : mode === 'part' ? partAmount : 0
  const balance = Math.round((total - paid) * 100) / 100
  const credit = useQuery({
    queryKey: ['creditCheck', cart.customerId, balance],
    queryFn: () => customersApi.creditCheck(cart.customerId!, Math.max(balance, 0)),
    enabled: !!cart.customerId && balance > 0,
  })

  // Garage customers get the garage price as default
  useEffect(() => {
    const level = customer.data?.priceLevel
    if (!level) return
    setCart((c) => ({ ...c, lines: c.lines.map((l) => l.productId === null ? l : ({ ...l, unitPrice: level === 'Garage' && l.garagePrice && l.sellUnitId === null ? l.garagePrice : l.sellingPrice })) }))
  }, [customer.data?.priceLevel])

  // Full payment: a single payment follows the total; split payments are edited by hand
  useEffect(() => {
    if (mode === 'full' && payments.length === 1) setPayments((p) => [{ ...p[0], amount: Math.round(total * 100) / 100 }])
  }, [total, mode, payments.length])

  const addProduct = async (id: number) => {
    const p = await productsApi.get(id)
    if (p.status !== 'Active') return setError(`${p.name} is ${p.status.toLowerCase()} and cannot be sold.`)
    addToCart(p)
  }

  const chooseProductUnit = async (id: number) => {
    setError(null)
    const p = await productsApi.get(id)
    if (p.status !== 'Active') return setError(`${p.name} is ${p.status.toLowerCase()} and cannot be sold.`)
    if (p.sellUnits.length === 0) return addToCart(p)
    setUnitQty({})
    setUnitChoiceProduct(p)
  }

  // Several units can be picked at once (e.g. 2 × 1 L and 1 × 250 ml); each becomes its own bill line
  const unitKey = (id: number | null) => String(id ?? 'main')
  const bumpUnit = (id: number | null, by: number) =>
    setUnitQty((q) => ({ ...q, [unitKey(id)]: Math.max(0, (q[unitKey(id)] ?? 0) + by) }))
  const addChosenUnits = () => {
    if (!unitChoiceProduct) return
    const picked = unitOptions.filter((o) => (unitQty[unitKey(o.id)] ?? 0) > 0)
    // Nothing picked: Enter adds one of the first unit
    if (picked.length === 0) addToCart(unitChoiceProduct, 1, unitOptions[0]?.id ?? null)
    for (const o of picked) addToCart(unitChoiceProduct, unitQty[unitKey(o.id)], o.id)
    setUnitChoiceProduct(null)
    refocus()
  }
  const unitOptions = unitChoiceProduct ? [
    { id: null, label: `1 ${unitChoiceProduct.unitSymbol ?? 'unit'}`, price: unitChoiceProduct.sellingPrice, min: unitChoiceProduct.minSellingPrice, factor: 1 },
    ...unitChoiceProduct.sellUnits.map((u) => ({ id: u.id, label: u.label, price: u.sellingPrice, min: u.minSellingPrice, factor: u.factor })),
  ] : []
  const pickedCount = unitOptions.reduce((t, o) => t + (unitQty[unitKey(o.id)] ?? 0), 0)
  const pickedTotal = unitOptions.reduce((t, o) => t + (unitQty[unitKey(o.id)] ?? 0) * o.price, 0)
  const pickedStock = unitOptions.reduce((t, o) => t + (unitQty[unitKey(o.id)] ?? 0) * o.factor, 0)
  // In the unit window: number keys add one more of that unit, Enter adds what is picked
  useEffect(() => {
    if (!unitChoiceProduct) return
    const onKey = (e: KeyboardEvent) => {
      const n = Number(e.key)
      if (Number.isInteger(n) && n >= 1 && n <= unitOptions.length) { e.preventDefault(); bumpUnit(unitOptions[n - 1].id, 1) }
      // Enter adds to the bill from anywhere in the window except the footer (Cancel)
      else if (e.key === 'Enter' && !(e.target instanceof Element && e.target.closest('.cds--modal-footer'))) { e.preventDefault(); addChosenUnits() }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  })

  const addByCode = async (value: string, matches: ProductListItem[] = []) => {
    setError(null)
    try {
      await addProduct((await productsApi.lookup(codeFromScan(value))).id)
    } catch (e) {
      if (e instanceof ApiError && e.status === 404 && matches.length === 1) return addProduct(matches[0].id)
      setError(e instanceof ApiError && e.status === 404 ? `No product found for "${value}". Pick one from the list.` : errorMessage(e))
    }
  }

  const updateLine = (key: string, patch: Partial<CartLine>) =>
    setCart((c) => ({ ...c, lines: c.lines.map((l) => (l.key === key ? { ...l, ...patch } : l)) }))

  const resetBill = () => {
    clearCart()
    setMode('full')
    setPayments([{ method: 'Cash', amount: 0 }])
    setPartAmount(0)
    setNote('')
    setTendered(null)
  }

  const sale = useMutation({
    mutationFn: (approvalPin?: string) => salesApi.create({
      customerId: cart.customerId, vehicleNo: cart.vehicleNo || null, billDiscount: mode === 'free' ? 0 : cart.billDiscount,
      approvalPin: approvalPin || null, notes: note.trim() || null, freeOfCharge: mode === 'free',
      items: cart.lines.map((l) => ({ productId: l.productId, quantity: l.quantity, unitPrice: l.unitPrice, discount: l.discount, sellUnitId: l.sellUnitId,
        ...(l.productId === null ? { manualName: l.name, manualUnit: l.unitLabel } : {}) })),
      payments: mode === 'full' ? payments.filter((p) => p.amount > 0) : mode === 'part' && partAmount > 0 ? [{ method: partMethod, amount: partAmount }] : [],
    }),
    onSuccess: (s) => {
      setCompleted(s)
      setSlipMobile(s.customerMobile ?? '')
      setSlipStatus(null)
      setApproval(null)
      setPin('')
      resetBill()
      queryClient.invalidateQueries({ queryKey: ['products'] })
      queryClient.invalidateQueries({ queryKey: ['sales'] })
      queryClient.invalidateQueries({ queryKey: ['customers'] })
    },
    onError: (e) => {
      if (e instanceof ApiError && approvalCodes.includes(e.code ?? '') && !isManager) setApproval({ reason: e.message })
      else if (e instanceof ApiError && e.code === 'invalid_pin') setError('The approval PIN is not valid.')
      else setError(errorMessage(e))
    },
  })

  const submit = () => {
    setError(null)
    if (cart.lines.length === 0) return setError('Add at least one item.')
    if (mode === 'free' && !note.trim()) return setError('Write the reason in the note for giving goods free of charge.')
    if ((mode === 'part' || mode === 'credit') && !cart.customerId) return setError('Choose a customer for a part-paid or credit sale.')
    if (mode === 'part' && (partAmount <= 0 || partAmount >= total)) return setError('Enter the amount the customer is paying now (less than the total).')
    if (balance < 0) return setError('Payments are more than the total. Enter the amount applied; change is shown below.')
    sale.mutate(undefined)
  }

  const sendSlip = async () => {
    if (!completed) return
    setSlipStatus(null)
    try {
      const how = await sendSlipOnWhatsApp(completed, slipMobile, settings.data?.shop.name ?? 'Shop')
      setSlipStatus(how === 'shared' ? 'Slip shared.' : 'Slip PDF saved and WhatsApp opened — attach the saved PDF if you want the printable copy.')
    } catch (e) {
      setSlipStatus(errorMessage(e))
    }
  }

  const inBill = new Map<number, number>()
  for (const l of cart.lines) if (l.productId !== null) inBill.set(l.productId, (inBill.get(l.productId) ?? 0) + l.quantity)
  const belowMin = mode !== 'free' && cart.lines.some((l) => l.unitPrice - l.discount / Math.max(l.quantity, 1) < l.minPrice)
  const cashPaid = mode === 'full' ? payments.filter((p) => p.method === 'Cash').reduce((s, p) => s + p.amount, 0) : mode === 'part' && partMethod === 'Cash' ? partAmount : 0

  return (
    <div className="pos">
      <div className="pos__main">
        <Tile className="pos__entry">
          <ProductSearch onPick={(id) => chooseProductUnit(id).catch((e) => setError(errorMessage(e)))} onCode={addByCode} onCamera={() => setScanning(true)}
            inBill={inBill} focusSignal={focusSignal} />
          <Button kind="tertiary" size="sm" renderIcon={Add} onClick={() => setManual({ name: '', unit: 'pcs', quantity: 1, price: 0 })}>Add manual item</Button>
        </Tile>

        {error && <InlineNotification kind="error" title={error} lowContrast onClose={() => setError(null)} />}

        <div className="pos__cart-wrap">
        <Table size="md" className="pos__cart">
          <TableHead>
            <TableRow>
              <TableHeader>Item</TableHeader>
              <TableHeader className="cell-end">Qty</TableHeader>
              <TableHeader className="cell-end">Unit price</TableHeader>
              <TableHeader className="cell-end">Discount</TableHeader>
              <TableHeader className="cell-end">Amount</TableHeader>
              <TableHeader />
            </TableRow>
          </TableHead>
          <TableBody>
            {cart.lines.map((l) => {
              const low = mode !== 'free' && l.unitPrice - l.discount / Math.max(l.quantity, 1) < l.minPrice
              const wholeUnits = l.sellUnitId !== null || !l.allowsDecimal
              return (
                <TableRow key={l.key}>
                  <TableCell>
                    <strong>{l.name}</strong>
                    <div className="cell-sub">{l.productId === null ? `Manual item / ${l.unitLabel}` : <>{l.sku} · range {formatAmount(l.minPrice)} – {formatAmount(l.sellingPrice)} / {l.unitLabel}
                      {l.quantity * l.factor > l.stock && <> <Tag type="red" size="sm">Only {l.stock} {l.unitSymbol} in stock</Tag></>}</>}</div>
                    {l.units.length > 1 && (
                      <Select id={`u-${l.key}`} labelText="" hideLabel size="sm" className="pos__unit" value={l.sellUnitId ?? ''}
                        onChange={(e) => changeLineUnit(l.key, e.target.value ? Number(e.target.value) : null)}>
                        {l.units.map((u) => <SelectItem key={u.sellUnitId ?? 'main'} value={u.sellUnitId ?? ''} text={u.label} />)}
                      </Select>
                    )}
                  </TableCell>
                  <TableCell className="cell-end">
                    <NumberInput id={`q-${l.key}`} label="" hideLabel size="sm" min={wholeUnits ? 1 : 0.001} step={wholeUnits ? 1 : 0.5}
                      value={l.quantity} onChange={(_e, { value }) => updateLine(l.key, { quantity: Number(value) || 0 })} />
                    <span className="cell-sub">{l.unitLabel}</span>
                  </TableCell>
                  <TableCell className="cell-end">
                    <NumberInput id={`p-${l.key}`} label="" hideLabel size="sm" hideSteppers min={0} value={mode === 'free' ? 0 : l.unitPrice} disabled={mode === 'free'}
                      invalid={low} invalidText="Below minimum" onChange={(_e, { value }) => updateLine(l.key, { unitPrice: Number(value) || 0 })} />
                  </TableCell>
                  <TableCell className="cell-end">
                    <NumberInput id={`d-${l.key}`} label="" hideLabel size="sm" hideSteppers min={0} value={l.discount} disabled={mode === 'free'}
                      onChange={(_e, { value }) => updateLine(l.key, { discount: Number(value) || 0 })} />
                  </TableCell>
                  <TableCell className="cell-end"><strong>{formatAmount(mode === 'free' ? 0 : l.quantity * l.unitPrice - l.discount)}</strong></TableCell>
                  <TableCell>
                    <Button kind="ghost" size="sm" hasIconOnly renderIcon={TrashCan} iconDescription="Remove"
                      onClick={() => setCart((c) => ({ ...c, lines: c.lines.filter((x) => x.key !== l.key) }))} />
                  </TableCell>
                </TableRow>
              )
            })}
          </TableBody>
        </Table>
        </div>
        {cart.lines.length === 0 && <p className="pos__empty">The bill is empty — scan a label or search above and click a product to add it.</p>}

        <div className="button-row">
          <Button kind="ghost" renderIcon={Pause} disabled={cart.lines.length === 0}
            onClick={() => holdCart(customer.data?.name ?? `Bill ${new Date().toLocaleTimeString()}`)}>Hold bill</Button>
          <Button kind="ghost" renderIcon={TrashCan} disabled={cart.lines.length === 0} onClick={resetBill}>Clear</Button>
          {held.map((h) => (
            <Tag key={h.id} type="purple" filter onClose={() => discardHeld(h.id)} onClick={() => resumeHeld(h.id)} title="Resume">
              {h.label} ({h.cart.lines.length})
            </Tag>
          ))}
        </div>
      </div>

      <aside className="pos__side">
        <Tile>
          <Stack gap={5}>
            <CustomerSelect customerId={cart.customerId} customer={cart.customerId ? customer.data : null}
              onChange={(id, vehicle) => setCart((c) => ({ ...c, customerId: id, vehicleNo: id ? vehicle ?? c.vehicleNo : '' }))} />
            {customer.data && (
              <div className="pos__customer">
                {customer.data.priceLevel === 'Garage' && <span>Garage prices applied</span>}
                {customer.data.account.outstanding > 0 && <span>Owes {formatMoney(customer.data.account.outstanding)}{customer.data.account.overdue > 0 && <> <Tag type="red" size="sm">overdue {formatMoney(customer.data.account.overdue)}</Tag></>}</span>}
                {customer.data.account.creditLimit > 0 && <span>Available credit {formatMoney(customer.data.account.availableCredit)}</span>}
              </div>
            )}
            {cart.customerId && (customer.data?.vehicles.length ?? 0) > 0 ? (
              <Select id="vehicle" labelText="Vehicle" value={cart.vehicleNo} onChange={(e) => setCart((c) => ({ ...c, vehicleNo: e.target.value }))}>
                <SelectItem value="" text="—" />
                {customer.data?.vehicles.map((v) => <SelectItem key={v.vehicleNo} value={v.vehicleNo} text={`${v.vehicleNo} ${v.make ?? ''} ${v.model ?? ''}`} />)}
              </Select>
            ) : (
              <TextInput id="vehicleNo" labelText="Vehicle no. (optional)" value={cart.vehicleNo} onChange={(e) => setCart((c) => ({ ...c, vehicleNo: e.target.value }))} />
            )}

            <div className="pos__totals">
              <div><span>Subtotal</span><span>{formatAmount(mode === 'free' ? 0 : subtotal)}</span></div>
              {mode !== 'free' && (
                <div className="inline-row">
                  <span>Bill discount</span>
                  <NumberInput id="billDiscount" label="" hideLabel size="sm" hideSteppers min={0} value={cart.billDiscount}
                    onChange={(_e, { value }) => setCart((c) => ({ ...c, billDiscount: Number(value) || 0 }))} />
                </div>
              )}
              <div className="pos__total"><span>Total</span><span>{mode === 'free' ? 'FREE' : formatMoney(total)}</span></div>
            </div>

            <RadioButtonGroup legendText="Payment" name="paymode" orientation="vertical" valueSelected={mode} onChange={(v) => setMode(v as PayMode)}>
              <RadioButton id="pm-full" value="full" labelText="Full payment" />
              <RadioButton id="pm-part" value="part" labelText="Part payment — customer gives some money now" />
              <RadioButton id="pm-credit" value="credit" labelText="Full credit — pay later" />
              <RadioButton id="pm-free" value="free" labelText="Free of charge" />
            </RadioButtonGroup>

            {mode === 'full' && (
              <div>
                {payments.map((p, i) => (
                  <div key={i} className="pos__payment">
                    <Select id={`pm-${i}`} labelText="" hideLabel size="sm" value={p.method}
                      onChange={(e) => setPayments(payments.map((x, j) => (j === i ? { ...x, method: e.target.value as PaymentMethod } : x)))}>
                      {paymentMethods.map((m) => <SelectItem key={m} value={m} text={methodLabel[m]} />)}
                    </Select>
                    <NumberInput id={`pa-${i}`} label="" hideLabel size="sm" hideSteppers min={0} value={p.amount} readOnly={payments.length === 1}
                      onChange={(_e, { value }) => setPayments(payments.map((x, j) => (j === i ? { ...x, amount: Number(value) || 0 } : x)))} />
                    {p.method === 'Cheque' && <>
                      <TextInput id={`cq-${i}`} labelText="" hideLabel size="sm" placeholder="Cheque no." value={p.chequeNo ?? ''}
                        onChange={(e) => setPayments(payments.map((x, j) => (j === i ? { ...x, chequeNo: e.target.value } : x)))} />
                      <DatePicker datePickerType="single" dateFormat="Y-m-d" onChange={(d: Date[]) => setPayments(payments.map((x, j) => (j === i ? { ...x, chequeDate: d[0]?.toLocaleDateString('en-CA') } : x)))}>
                        <DatePickerInput id={`cd-${i}`} labelText="" hideLabel size="sm" placeholder="Cheque date" />
                      </DatePicker>
                    </>}
                    {(p.method === 'Card' || p.method === 'BankTransfer') && (
                      <TextInput id={`ref-${i}`} labelText="" hideLabel size="sm" placeholder="Reference" value={p.reference ?? ''}
                        onChange={(e) => setPayments(payments.map((x, j) => (j === i ? { ...x, reference: e.target.value } : x)))} />
                    )}
                    {payments.length > 1 && <Button kind="ghost" size="sm" hasIconOnly renderIcon={TrashCan} iconDescription="Remove" onClick={() => setPayments(payments.filter((_, j) => j !== i))} />}
                  </div>
                ))}
                <Button kind="ghost" size="sm" renderIcon={Add} onClick={() => setPayments([...payments.map((p) => ({ ...p, amount: payments.length === 1 ? 0 : p.amount })), { method: 'Card', amount: 0 }])}>Split payment</Button>
              </div>
            )}

            {mode === 'part' && (
              <div className="pos__payment">
                <Select id="part-method" labelText="Paid by" size="sm" value={partMethod} onChange={(e) => setPartMethod(e.target.value as PaymentMethod)}>
                  {paymentMethods.filter((m) => m !== 'Cheque').map((m) => <SelectItem key={m} value={m} text={methodLabel[m]} />)}
                </Select>
                <NumberInput id="part-amount" label="Amount paid now" size="sm" hideSteppers min={0} value={partAmount} onChange={(_e, { value }) => setPartAmount(Number(value) || 0)} />
              </div>
            )}

            {mode !== 'free' && cashPaid > 0 && (
              <NumberInput id="tendered" label="Cash given by customer (for change)" size="sm" hideSteppers allowEmpty value={tendered ?? ''}
                helperText={tendered != null && tendered >= cashPaid ? `Change: ${formatMoney(tendered - cashPaid)}` : undefined}
                onChange={(_e, { value }) => setTendered(value === '' ? null : Number(value))} />
            )}

            <TextArea id="note" labelText={mode === 'free' ? 'Note — reason for free of charge *' : 'Note (printed on the slip)'} rows={2} value={note}
              placeholder={mode === 'free' ? 'e.g. Warranty replacement for INV-2026-000123' : 'e.g. Customer will collect the rest tomorrow'}
              invalid={mode === 'free' && !note.trim() && cart.lines.length > 0} invalidText="A reason is required"
              onChange={(e) => setNote(e.target.value)} />

            {mode === 'free' && <InlineNotification kind="warning" lowContrast hideCloseButton title="Free of charge" subtitle={isManager ? 'Stock is reduced; the cost is recorded as a loss.' : 'A manager PIN is needed. Stock is reduced and the cost is recorded.'} />}
            {balance > 0 && mode !== 'free' && (
              <InlineNotification kind={credit.data?.blocked || !cart.customerId ? 'warning' : 'info'} lowContrast hideCloseButton
                title={`On credit: ${formatMoney(balance)}`}
                subtitle={!cart.customerId ? 'Choose a customer to give goods on credit.' : credit.data?.blocked ? `${credit.data.blockReason} Manager approval needed.` : `Due in ${customer.data?.creditPeriodDays ?? 30} days.`} />
            )}
            {belowMin && !isManager && <InlineNotification kind="warning" lowContrast hideCloseButton title="Below minimum price" subtitle="A manager PIN will be needed to complete this sale." />}

            <Button size="lg" className="pos__complete" renderIcon={CheckmarkFilled} disabled={sale.isPending || cart.lines.length === 0} onClick={submit}>
              {sale.isPending ? 'Saving…' : mode === 'free' ? 'Give free of charge' : `Complete sale ${formatMoney(total)}`}
            </Button>
          </Stack>
        </Tile>
      </aside>

      <Modal open={!!manual} modalHeading="Add manual item" primaryButtonText="Add to bill" secondaryButtonText="Cancel"
        primaryButtonDisabled={!manual?.name.trim() || !manual.unit.trim() || manual.quantity <= 0 || (mode !== 'free' && manual.price <= 0)}
        onRequestClose={() => { setManual(null); refocus() }} onRequestSubmit={() => {
          if (!manual) return
          addManualLine(manual.name.trim(), manual.unit.trim(), manual.quantity, manual.price)
          setManual(null)
          refocus()
        }}>
        {manual && <Stack gap={4}>
          <TextInput id="manual-name" labelText="Product name" maxLength={200} value={manual.name} onChange={(e) => setManual({ ...manual, name: e.target.value })} />
          <TextInput id="manual-unit" labelText="Unit" maxLength={30} value={manual.unit} onChange={(e) => setManual({ ...manual, unit: e.target.value })} />
          <NumberInput id="manual-qty" label="Quantity" min={0.001} step={1} hideSteppers value={manual.quantity} onChange={(_e, { value }) => setManual({ ...manual, quantity: Number(value) || 0 })} />
          <NumberInput id="manual-price" label="Unit price (LKR)" min={0} hideSteppers value={manual.price} disabled={mode === 'free'} onChange={(_e, { value }) => setManual({ ...manual, price: Number(value) || 0 })} />
          <strong>Amount: {formatMoney(mode === 'free' ? 0 : manual.quantity * manual.price)}</strong>
          <p className="form-hint">Manual items are recorded on the sale without changing inventory stock.</p>
        </Stack>}
      </Modal>

      <Modal open={scanning} passiveModal modalHeading="Scan product" onRequestClose={() => { setScanning(false); refocus() }}>
        {scanning && <QrScanner onScan={(t) => addByCode(t)} />}
        <p className="form-hint">Each scan adds one item. Close when done.</p>
      </Modal>

      <Modal open={!!unitChoiceProduct} selectorPrimaryFocus=".unit-choice__pick" modalLabel="Which units is the customer buying? Pick one or more."
        modalHeading={unitChoiceProduct?.name ?? ''} primaryButtonText={pickedCount ? `Add ${formatNumber(pickedCount)} to bill · ${formatMoney(pickedTotal)}` : 'Add to bill'}
        secondaryButtonText="Cancel" primaryButtonDisabled={pickedCount === 0}
        onRequestSubmit={addChosenUnits} onRequestClose={() => { setUnitChoiceProduct(null); refocus() }}>
        {unitChoiceProduct && (
          <Stack gap={4}>
            <div className="unit-choices" role="group" aria-label="Selling units">
              {unitOptions.map((o, i) => {
                const qty = unitQty[unitKey(o.id)] ?? 0
                const short = o.factor > unitChoiceProduct.stockQuantity
                return (
                  <div key={o.id ?? 'main'} className={`unit-choice${qty ? ' is-picked' : ''}${short ? ' is-out' : ''}`}>
                    <button type="button" className="unit-choice__pick" aria-pressed={qty > 0} onClick={() => bumpUnit(o.id, 1)}>
                      <span className="unit-choice__key">Press {i + 1}</span>
                      <span className="unit-choice__label">{o.label}</span>
                      <span className="unit-choice__price">{formatMoney(o.price)}</span>
                      {o.min != null && o.min < o.price && <span className="unit-choice__min">lowest {formatMoney(o.min)}</span>}
                      {short && <Tag type="red" size="sm">Not enough stock</Tag>}
                    </button>
                    <div className="unit-choice__qty">
                      <Button kind="ghost" size="sm" hasIconOnly renderIcon={Subtract} iconDescription={`One less ${o.label}`} disabled={qty === 0} onClick={() => bumpUnit(o.id, -1)} />
                      <span aria-live="polite">{qty ? `× ${formatNumber(qty)}` : 'Not picked'}</span>
                      <Button kind="ghost" size="sm" hasIconOnly renderIcon={Add} iconDescription={`One more ${o.label}`} onClick={() => bumpUnit(o.id, 1)} />
                    </div>
                  </div>
                )
              })}
            </div>
            <p className="form-hint">
              {formatNumber(unitChoiceProduct.stockQuantity)} {unitChoiceProduct.unitSymbol ?? ''} in stock
              {pickedStock > 0 && <> · picked {formatNumber(pickedStock)} {unitChoiceProduct.unitSymbol ?? ''}</>}
              {pickedStock > unitChoiceProduct.stockQuantity && <> <Tag type="red" size="sm">More than in stock</Tag></>}
              {' '}· tap a unit (or press its number) to add one more; each unit becomes its own bill line.
            </p>
          </Stack>
        )}
      </Modal>

      <Modal open={!!approval} modalHeading="Manager approval" primaryButtonText="Approve & complete" secondaryButtonText="Cancel"
        onRequestClose={() => setApproval(null)} onRequestSubmit={() => sale.mutate(pin)} primaryButtonDisabled={pin.length < 4 || sale.isPending}>
        <Stack gap={5}>
          <p>{approval?.reason}</p>
          <PasswordInput id="pin" labelText="Manager / Admin PIN" value={pin} onChange={(e) => setPin(e.target.value)} autoFocus inputMode="numeric" />
        </Stack>
      </Modal>

      <Modal open={!!completed} passiveModal modalHeading={`Sale ${completed?.saleNo} completed`} onRequestClose={() => { setCompleted(null); refocus() }}>
        {completed && (
          <Stack gap={5}>
            <div className="pos__done-head">
              <p className="pos__done-total">{completed.isFreeOfCharge ? 'Free of charge' : formatMoney(completed.total)}</p>
              {isFullyPaid(completed) && <img src="/brand/paid-stamp.png" alt="Paid in full" className="pos__done-stamp" />}
            </div>
            {completed.balanceAmount > 0 && <InlineNotification kind="info" lowContrast hideCloseButton title={`${formatMoney(completed.balanceAmount)} on credit`} subtitle={`${completed.customerName} · due ${formatDate(completed.dueDate)}`} />}
            <div className="button-row">
              <Button renderIcon={Printer} onClick={() => openPdf(`/sales/${completed.id}/receipt.pdf`)}>Print slip</Button>
              <Button kind="tertiary" renderIcon={Download} onClick={() => openPdf(`/sales/${completed.id}/receipt.pdf`, { format: 'a4' })}>A5 invoice</Button>
              <Button kind="ghost" onClick={() => navigate(`/sales/${completed.id}`)}>View sale</Button>
            </div>
            <div className="inline-row">
              <TextInput id="slip-mobile" labelText="WhatsApp number" placeholder="07X XXX XXXX" value={slipMobile} onChange={(e) => setSlipMobile(e.target.value)} />
              <Button renderIcon={Chat} disabled={slipMobile.replace(/\D/g, '').length < 9} onClick={sendSlip}>Send slip on WhatsApp</Button>
            </div>
            {slipStatus && <p className="form-hint">{slipStatus}</p>}
          </Stack>
        )}
      </Modal>
    </div>
  )
}
