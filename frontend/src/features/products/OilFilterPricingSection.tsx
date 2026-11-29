import { Column, FormGroup, Grid, NumberInput, Tile } from '@carbon/react'
import type { SaveProduct } from './api'
import { oilFilterMinimumPrice } from './oilFilterPricing'

interface Props {
  form: SaveProduct
  percent: number
  onMrpChange: (mrp: number) => void
}

export function OilFilterPricingSection({ form, percent, onMrpChange }: Props) {
  const minimumPrice = form.sellingPrice > 0
    ? oilFilterMinimumPrice(form.sellingPrice, percent)
    : ''

  return (
    <Tile>
      <FormGroup legendText="Oil-filter pricing (LKR)">
        <Grid narrow>
          <Column sm={4} md={4} lg={5}>
            <NumberInput id="oil-filter-mrp" label="MRP / maximum selling price *" min={0} step={0.01} hideSteppers
              value={form.sellingPrice} onChange={(_e, { value }) => onMrpChange(Number(value) || 0)} />
          </Column>
          <Column sm={4} md={4} lg={5}>
            <NumberInput id="oil-filter-minimum" label={`Minimum selling price (${percent}% of MRP)`} min={0} step={0.01} hideSteppers
              value={minimumPrice} readOnly />
          </Column>
          <Column sm={4} md={8} lg={16}>
            <p className="form-hint">The MRP is saved as the maximum price. The minimum is calculated using the oil-filter percentage in Settings.</p>
          </Column>
        </Grid>
      </FormGroup>
    </Tile>
  )
}
