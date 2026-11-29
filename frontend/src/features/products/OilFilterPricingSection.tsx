import { Column, FormGroup, Grid, InlineNotification, NumberInput, Tile } from '@carbon/react'
import { pricingBelowCost, ProfitTable } from './PricingSection'
import type { SaveProduct } from './api'
import { oilFilterMinimumPrice } from './oilFilterPricing'

interface Props {
  form: SaveProduct
  minimumPercent: number
  costPercent: number
  mainLabel: string
  isAdmin: boolean
  isNew: boolean
  currentStock: number
  costPrice: number
  onMrpChange: (mrp: number) => void
}

export function OilFilterPricingSection({
  form, minimumPercent, costPercent, mainLabel, isAdmin, isNew, currentStock, costPrice, onMrpChange,
}: Props) {
  const minimumPrice = form.sellingPrice > 0
    ? oilFilterMinimumPrice(form.sellingPrice, minimumPercent)
    : ''
  const pricingForm = { ...form, costPrice, minSellingPrice: minimumPrice === '' ? null : minimumPrice }
  const belowCost = pricingBelowCost(pricingForm)
  const stockQty = isNew ? form.openingStock ?? 0 : currentStock

  return (
    <Tile>
      <FormGroup legendText="Oil-filter pricing (LKR)">
        <Grid narrow>
          <Column sm={4} md={4} lg={5}>
            <NumberInput id="oil-filter-cost" label={`Cost price per ${mainLabel}`} min={0} step={0.01} hideSteppers
              value={costPrice} readOnly helperText={`${costPercent}% of MRP`} />
          </Column>
          <Column sm={4} md={4} lg={5}>
            <NumberInput id="oil-filter-mrp" label="MRP / maximum selling price *" min={0} step={0.01} hideSteppers
              value={form.sellingPrice} onChange={(_e, { value }) => onMrpChange(Number(value) || 0)} />
          </Column>
          <Column sm={4} md={4} lg={5}>
            <NumberInput id="oil-filter-minimum" label={`Minimum selling price (${minimumPercent}% of MRP)`} min={0} step={0.01} hideSteppers
              value={minimumPrice} readOnly />
          </Column>
          <Column sm={4} md={8} lg={16}>
            <p className="form-hint">Cost and minimum price are calculated from MRP using the oil-filter percentages in Settings.</p>
          </Column>
          <Column sm={4} md={8} lg={16}>
            <h4 className="modal-section">Profit</h4>
            <ProfitTable mainLabel={mainLabel} costPrice={costPrice} sellingPrice={form.sellingPrice}
              minSellingPrice={pricingForm.minSellingPrice} sellUnits={form.sellUnits} stockQty={stockQty}
              stockLabel={isNew ? 'opening stock' : 'current stock'}
              emptyHint={isNew ? 'Enter opening stock in the Stock card to see the profit on your stock.' : 'Profit on stock appears when this product has stock.'} />
            {belowCost && (
              <InlineNotification kind={isAdmin ? 'warning' : 'error'} lowContrast hideCloseButton title="Below cost"
                subtitle={isAdmin ? 'The minimum price is below cost. You can save as Admin.' : 'The minimum price is below cost. Only an Admin can save this.'} />
            )}
          </Column>
        </Grid>
      </FormGroup>
    </Tile>
  )
}
