import { Checkbox, DatePicker, DatePickerInput, FilterableMultiSelect, NumberInput, Select, SelectItem, TextInput } from '@carbon/react'
import type { Attribute } from '../catalog/api'

interface Props {
  attribute: Attribute
  value: string | null | undefined
  onChange: (value: string | null) => void
  invalidText?: string
}

// Renders the right Carbon input for an attribute definition (srs/04 §4.3)
export function AttributeField({ attribute: a, value, onChange, invalidText }: Props) {
  const label = `${a.name}${a.unit ? ` (${a.unit})` : ''}${a.isRequired ? ' *' : ''}`
  const id = `attr-${a.id}`
  switch (a.dataType) {
    case 'Select':
      return (
        <Select id={id} labelText={label} value={value ?? ''} onChange={(e) => onChange(e.target.value || null)} invalid={!!invalidText} invalidText={invalidText}>
          <SelectItem value="" text="—" />
          {value && !a.options.includes(value) && <SelectItem value={value} text={`${value} (old option)`} />}
          {a.options.map((o) => <SelectItem key={o} value={o} text={o} />)}
        </Select>
      )
    case 'MultiSelect': {
      const selected = (value ?? '').split(',').map((v) => v.trim()).filter(Boolean)
      return (
        <FilterableMultiSelect id={id} titleText={label} items={a.options} itemToString={(i) => i ?? ''} initialSelectedItems={selected}
          onChange={({ selectedItems }: { selectedItems: string[] }) => onChange(selectedItems.length ? selectedItems.join(', ') : null)} />
      )
    }
    case 'Number':
    case 'Decimal':
      return (
        <NumberInput id={id} label={label} value={value ?? ''} allowEmpty hideSteppers step={a.dataType === 'Number' ? 1 : 0.01}
          min={a.minValue ?? undefined} max={a.maxValue ?? undefined} invalid={!!invalidText} invalidText={invalidText}
          onChange={(_e, { value: v }) => onChange(v === '' || v == null ? null : String(v))} />
      )
    case 'Boolean':
      return <Checkbox id={id} labelText={label} checked={value === 'true'} onChange={(_e, { checked }) => onChange(checked ? 'true' : 'false')} />
    case 'Date':
      return (
        <DatePicker datePickerType="single" dateFormat="Y-m-d" value={value ?? undefined}
          onChange={(dates: Date[]) => onChange(dates[0] ? dates[0].toLocaleDateString('en-CA') : null)}>
          <DatePickerInput id={id} labelText={label} placeholder="yyyy-mm-dd" invalid={!!invalidText} invalidText={invalidText} />
        </DatePicker>
      )
    default:
      return <TextInput id={id} labelText={label} value={value ?? ''} onChange={(e) => onChange(e.target.value || null)} invalid={!!invalidText} invalidText={invalidText} />
  }
}
