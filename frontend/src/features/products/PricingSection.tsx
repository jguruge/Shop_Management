import { useEffect, useState } from 'react'
import {
  Button, Checkbox, Column, FormGroup, Grid, InlineNotification, NumberInput, RadioButton, RadioButtonGroup, Select, SelectItem,
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow, TextInput, Tile,
} from '@carbon/react'
import { Add, TrashCan } from '@carbon/icons-react'
import { formatAmount, formatMoney, formatNumber } from '../../lib/format'
import type { Unit } from '../catalog/api'
import type { SaveProduct, SellUnitInput } from './api'

interface Measure { label: string; toMain: number }

// Measures a selling unit can be expressed in, relative to the product's main unit
function measuresFor(unit: Unit | undefined): Measure[] {
  switch (unit?.symbol) {
    case 'L': return [{ label: 'ml', toMain: 0.001 }, { label: 'L', toMain: 1 }]
    case 'kg': return [{ label: 'g', toMain: 0.001 }, { label: 'kg', toMain: 1 }]
    case 'm': return [{ label: 'cm', toMain: 0.01 }, { label: 'm', toMain: 1 }]
    default: return [{ label: unit?.symbol ?? 'unit', toMain: 1 }]
  }
}

const quickUnits: Record<string, number[]> = { L: [0.1, 0.25, 0.5], kg: [0.25, 0.5], m: [0.1, 0.5] }

// Express a factor in the nicest measure: 0.1 L → 100 ml
function split(factor: number, measures: Measure[]) {
  const m = measures.find((x) => factor < 1 && x.toMain < 1) ?? measures[measures.length - 1]
  return { amount: Math.round((factor / m.toMain) * 1000) / 1000, measure: m }
}

export function soldByOptions(unit: Unit | undefined) {
  const measures = measuresFor(unit)
  const factors = quickUnits[unit?.symbol ?? ''] ?? [2, 5]
  return factors.map((factor) => {
    const { amount, measure } = split(factor, measures)
    return { factor, label: `${amount} ${measure.label}` }
  })
}

const round = (v: number, to = 1) => Math.round(v / to) * to
const num = (v: number | string | undefined | null) => (v === '' || v == null || Number.isNaN(Number(v)) ? null : Number(v))

interface Props {
  form: SaveProduct
  set: <K extends keyof SaveProduct>(key: K, value: SaveProduct[K]) => void
  units: Unit[]
  isAdmin: boolean
  isNew: boolean
  currentStock: number
}

export function PricingSection({ form, set, units, isAdmin, isNew, currentStock }: Props) {
  const mainUnit = units.find((u) => u.id === form.unitId)
  const measures = measuresFor(mainUnit)
  const mainLabel = mainUnit?.symbol ?? 'unit'

  // Optional: work the cost out from the supplier invoice
  const [costMode, setCostMode] = useState<'manual' | 'invoice'>('manual')
  const [invoice, setInvoice] = useState({ no: '', total: 0 })
  const openingStock = form.openingStock ?? 0

  useEffect(() => {
    if (costMode !== 'invoice') return
    if (invoice.total > 0 && openingStock > 0) set('costPrice', Math.round((invoice.total / openingStock) * 10000) / 10000)
    if (isNew) set('openingReference', invoice.no.trim() || null)
    // set is stable for this form; only the invoice inputs drive the update
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [costMode, invoice.total, openingStock, invoice.no, isNew])

  const setUnit = (i: number, patch: Partial<SellUnitInput>) => set('sellUnits', form.sellUnits.map((u, j) => (j === i ? { ...u, ...patch } : u)))
  const addUnit = (factor: number) => {
    const { amount, measure } = split(factor, measures)
    set('sellUnits', [...form.sellUnits, {
      label: `${amount} ${measure.label}`, factor,
      sellingPrice: round(form.sellingPrice * factor, 10) || 0,
      minSellingPrice: form.minSellingPrice != null ? round(form.minSellingPrice * factor, 10) : null,
    }])
  }

  const stockQty = isNew ? form.openingStock ?? 0 : currentStock
  const belowCost = pricingBelowCost(form)
  const minInvalid = form.minSellingPrice != null && form.minSellingPrice > form.sellingPrice

  return (
    <Tile>
      <FormGroup legendText="Pricing (LKR)">
        <Grid narrow>
          <Column sm={4} md={4} lg={10}>
            <RadioButtonGroup legendText="Cost price" name="costMode" valueSelected={costMode} onChange={(v) => setCostMode(v as 'manual' | 'invoice')}>
              <RadioButton id="cost-manual" value="manual" labelText="Enter cost price" />
              <RadioButton id="cost-invoice" value="invoice" labelText="Work it out from the supplier invoice" />
            </RadioButtonGroup>
          </Column>


          {costMode === 'invoice' && (
            <Column sm={4} md={8} lg={16}>
              <div className="invoice-cost">
                <TextInput id="inv-no" labelText="Invoice no. (optional)" placeholder="e.g. INPAN015094" value={invoice.no} onChange={(e) => setInvoice({ ...invoice, no: e.target.value })} />
                <NumberInput id="inv-total" label="Invoice total for this product (LKR)" hideSteppers min={0} value={invoice.total}
                  onChange={(_e, { value }) => setInvoice({ ...invoice, total: Number(value) || 0 })} />
              </div>
              <p className="form-hint">
                {invoice.total > 0 && openingStock > 0
                  ? <>Cost = {formatMoney(invoice.total)} ÷ {formatNumber(openingStock)} {mainLabel} = <strong>{formatMoney(invoice.total / openingStock)} per {mainLabel}</strong></>
                  : 'Enter the invoice total and opening stock in the Stock card to calculate cost per unit.'}
              </p>
            </Column>
          )}

          <Column sm={4} md={2} lg={4}>
            <NumberInput id="cost" label={`Cost per ${mainLabel}`} min={0} step={0.01} hideSteppers value={form.costPrice} readOnly={costMode === 'invoice'}
              helperText={costMode === 'invoice' ? 'From the invoice' : undefined} onChange={(_e, { value }) => set('costPrice', num(value) ?? 0)} />
          </Column>
          <Column sm={4} md={2} lg={4}>
            <NumberInput id="selling" label={`Maximum selling price per ${mainLabel} *`} min={0} step={0.01} hideSteppers value={form.sellingPrice}
              onChange={(_e, { value }) => set('sellingPrice', num(value) ?? 0)} />
          </Column>
          <Column sm={4} md={2} lg={4}>
            <NumberInput id="min" label={`Minimum price per ${mainLabel}`} min={0} step={0.01} hideSteppers allowEmpty value={form.minSellingPrice ?? ''}
              invalid={minInvalid} invalidText="Must not be higher than the selling price" onChange={(_e, { value }) => set('minSellingPrice', num(value))} />
          </Column>
          <Column sm={4} md={2} lg={4}>
            <NumberInput id="garage" label="Garage / wholesale price" min={0} step={0.01} hideSteppers allowEmpty value={form.garagePrice ?? ''}
              onChange={(_e, { value }) => set('garagePrice', num(value))} />
          </Column>

          <Column sm={4} md={8} lg={16}>
            <h4 className="modal-section">Other selling units</h4>
            <p className="form-hint">Sell the same stock in smaller amounts, e.g. loose oil by 100 ml. Each unit has its own price; stock is reduced in {mainLabel}.</p>
            {form.sellUnits.map((u, i) => {
              const { amount, measure } = split(u.factor, measures)
              return (
                <div key={u.id ?? `new-${i}`} className="sell-unit-row">
                  <NumberInput id={`su-amt-${i}`} label="Amount" hideSteppers min={0} value={amount}
                    onChange={(_e, { value }) => { const a = Number(value) || 0; setUnit(i, { factor: a * measure.toMain, label: `${a} ${measure.label}` }) }} />
                  <Select id={`su-m-${i}`} labelText="Measure" value={measure.label}
                    onChange={(e) => { const m = measures.find((x) => x.label === e.target.value)!; setUnit(i, { factor: amount * m.toMain, label: `${amount} ${m.label}` }) }}>
                    {measures.map((m) => <SelectItem key={m.label} value={m.label} text={m.label} />)}
                  </Select>
                  <TextInput id={`su-l-${i}`} labelText="Name on bill" value={u.label} onChange={(e) => setUnit(i, { label: e.target.value })} />
                  <NumberInput id={`su-s-${i}`} label="Maximum selling price" hideSteppers min={0} value={u.sellingPrice} onChange={(_e, { value }) => setUnit(i, { sellingPrice: Number(value) || 0 })} />
                  <NumberInput id={`su-n-${i}`} label="Minimum selling price" hideSteppers min={0} allowEmpty value={u.minSellingPrice ?? ''}
                    invalid={u.minSellingPrice != null && u.minSellingPrice > u.sellingPrice} invalidText="Above selling price"
                    onChange={(_e, { value }) => setUnit(i, { minSellingPrice: num(value) })} />
                  <div className="sell-unit-cost"><span>Cost for {u.label || `${amount} ${measure.label}`}</span><strong>{formatMoney(form.costPrice * u.factor)}</strong></div>
                  <Button kind="ghost" hasIconOnly renderIcon={TrashCan} iconDescription="Remove unit" onClick={() => set('sellUnits', form.sellUnits.filter((_, j) => j !== i))} />
                </div>
              )
            })}
            <div className="button-row">
              <Button kind="ghost" size="sm" renderIcon={Add} onClick={() => addUnit(mainLabel === 'L' || mainLabel === 'kg' ? 0.5 : 2)}>Add selling unit</Button>
            </div>
          </Column>

          <Column sm={4} md={8} lg={16}>
            <h4 className="modal-section">Profit</h4>
            <ProfitTable mainLabel={mainLabel} costPrice={form.costPrice} sellingPrice={form.sellingPrice} minSellingPrice={form.minSellingPrice}
              sellUnits={form.sellUnits} stockQty={stockQty}
              stockLabel={isNew ? 'opening stock' : 'current stock'}
              emptyHint={isNew ? 'Enter opening stock in the Stock card to see the profit on your stock.' : 'Profit on stock appears when this product has stock.'} />
            {belowCost && (
              <InlineNotification kind={isAdmin ? 'warning' : 'error'} lowContrast hideCloseButton title="Below cost"
                subtitle={isAdmin ? 'A minimum price is below cost. You can save as Admin.' : 'A minimum price is below cost. Only an Admin can save this.'} />
            )}
            <Checkbox id="taxable" labelText="VAT applies" checked={form.isTaxable} onChange={(_e, { checked }) => set('isTaxable', checked)} />
          </Column>
        </Grid>
      </FormGroup>
    </Tile>
  )
}

export function pricingBelowCost(form: SaveProduct) {
  if (form.costPrice <= 0) return false
  const min = form.minSellingPrice ?? form.sellingPrice
  return min < form.costPrice - 0.005 || form.sellUnits.some((u) => (u.minSellingPrice ?? u.sellingPrice) < form.costPrice * u.factor - 0.005)
}

interface ProfitProps {
  mainLabel: string
  costPrice: number
  sellingPrice: number
  minSellingPrice: number | null
  sellUnits: { label: string; factor: number; sellingPrice: number; minSellingPrice: number | null }[]
  stockQty: number
  stockLabel?: string
  emptyHint?: string
}

// Minimum profit per unit alongside the minimum and maximum prices.
export function ProfitTable({ mainLabel, costPrice, sellingPrice, minSellingPrice, sellUnits, stockQty, stockLabel = 'stock', emptyHint }: ProfitProps) {
  const rows = [
    { label: `1 ${mainLabel}`, factor: 1, selling: sellingPrice, min: minSellingPrice ?? sellingPrice },
    ...sellUnits.filter((u) => u.label && u.factor > 0).map((u) => ({ label: u.label, factor: u.factor, selling: u.sellingPrice, min: u.minSellingPrice ?? u.sellingPrice })),
  ].map((r) => {
    const cost = costPrice * r.factor
    return { ...r, cost, profitMin: r.min - cost, margin: r.min > 0 ? ((r.min - cost) / r.min) * 100 : null }
  })
  return (
    <>
      <div className="profit-table-wrap">
      <Table size="sm" className="profit-table">
        <TableHead>
          <TableRow>
            <TableHeader>Unit</TableHeader>
            <TableHeader className="cell-end">Cost</TableHeader>
            <TableHeader className="cell-end">Minimum selling</TableHeader>
            <TableHeader className="cell-end">Profit at minimum</TableHeader>
            <TableHeader className="cell-end">Maximum selling</TableHeader>
          </TableRow>
        </TableHead>
        <TableBody>
          {rows.map((r) => {
            return (
              <TableRow key={r.label}>
                <TableCell>{r.label}</TableCell>
                <TableCell className="cell-end">{formatAmount(r.cost)}</TableCell>
                <TableCell className="cell-end">{formatAmount(r.min)}</TableCell>
                <TableCell className={`cell-end ${r.profitMin < 0 ? 'text-negative' : ''}`}>
                  <strong>{formatAmount(r.profitMin)}</strong>{r.margin != null && <span className="cell-sub">{r.margin.toFixed(1)}% margin</span>}
                </TableCell>
                <TableCell className="cell-end">{formatAmount(r.selling)}</TableCell>
              </TableRow>
            )
          })}
        </TableBody>
      </Table>
      </div>
      {stockQty > 0
        ? <p className="form-hint">Total profit at minimum = profit per {mainLabel} ({formatMoney(rows[0].profitMin)}) × {formatNumber(stockQty)} {mainLabel} {stockLabel}: <strong>{formatMoney(rows[0].profitMin * stockQty)}</strong>. Stock value at cost: {formatMoney(stockQty * costPrice)}.</p>
        : emptyHint && <p className="form-hint">{emptyHint}</p>}
    </>
  )
}
