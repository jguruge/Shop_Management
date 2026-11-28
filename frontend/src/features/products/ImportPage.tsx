import { useState } from 'react'
import {
  Button, Checkbox, ComboBox, FileUploaderDropContainer, Form, InlineNotification, NumberInput, Select, SelectItem, Stack, TextInput, Tile,
} from '@carbon/react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { errorMessage } from '../../lib/api'
import { catalogApi, flattenCategories } from '../catalog/api'
import { productsApi, type ImportResult } from './api'

const template = 'Name,Sku,Type,Category,Brand,Unit,CostPrice,SellingPrice,MinSellingPrice,ReorderLevel,OpeningStock,Barcode,ShelfLocation\n' +
  'Havoline ProDS 5W-30 1L,,Engine Oil,Petrol Engine Oil,Havoline,Bottle,2500,3200,3000,5,12,,Rack A-1\n'

export default function ImportPage() {
  const queryClient = useQueryClient()
  const [file, setFile] = useState<File | null>(null)
  const [result, setResult] = useState<ImportResult | null>(null)
  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const brands = useQuery({ queryKey: ['brands'], queryFn: catalogApi.brands })
  const categories = flattenCategories(tree.data ?? [])

  const run = useMutation({
    mutationFn: (dryRun: boolean) => productsApi.import(file!, dryRun),
    onSuccess: (r) => { setResult(r); if (!r.dryRun) queryClient.invalidateQueries({ queryKey: ['products'] }) },
  })

  const [bulk, setBulk] = useState({ categoryId: null as number | null, brandId: null as number | null, mode: 'percent', value: 0, applyToMinPrice: true, roundTo: 10, reason: '' })
  const bulkUpdate = useMutation({
    mutationFn: () => productsApi.bulkPrice({
      categoryId: bulk.categoryId, brandId: bulk.brandId, applyToMinPrice: bulk.applyToMinPrice, roundTo: bulk.roundTo, reason: bulk.reason || undefined,
      percent: bulk.mode === 'percent' ? bulk.value : null, amount: bulk.mode === 'amount' ? bulk.value : null,
    }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['products'] }),
  })

  return (
    <>
      <PageHeader title="Import & bulk price update" />
      <Stack gap={7}>
        <Tile>
          <h3 className="tile-title">Import products from CSV</h3>
          <p className="form-hint">Columns: {template.split('\n')[0]}. <a href={`data:text/csv;charset=utf-8,${encodeURIComponent(template)}`} download="products-template.csv">Download template</a>.
            Products whose type has required attributes are imported as Draft so you can complete them.</p>
          <FileUploaderDropContainer labelText={file ? file.name : 'Drag a CSV file here or click to choose'} accept={['.csv', 'text/csv']}
            onAddFiles={(_e, { addedFiles }) => { setFile(addedFiles[0] ?? null); setResult(null) }} />
          <div className="button-row">
            <Button kind="secondary" disabled={!file || run.isPending} onClick={() => run.mutate(true)}>Check file</Button>
            <Button disabled={!file || run.isPending || !result?.dryRun || result.failed > 0} onClick={() => run.mutate(false)}>Import</Button>
          </div>
          {run.error && <InlineNotification kind="error" title="Import failed" subtitle={errorMessage(run.error)} lowContrast />}
          {result && (
            <>
              <InlineNotification kind={result.failed ? 'warning' : 'success'} lowContrast hideCloseButton
                title={result.dryRun ? 'Check complete' : 'Import complete'}
                subtitle={result.dryRun ? `${result.rows.length - result.failed} rows ready, ${result.failed} with errors.` : `${result.created} products created, ${result.failed} failed.`} />
              <SimpleTable size="sm" rows={result.rows} rowKey={(r) => r.row}
                columns={[
                  { key: 'row', header: 'Row', render: (r) => r.row },
                  { key: 'name', header: 'Name', render: (r) => r.name ?? '—' },
                  { key: 'result', header: 'Result', render: (r) => (r.error ? <span className="text-negative">{r.error}</span> : 'OK') },
                ]} />
            </>
          )}
        </Tile>

        <Tile>
          <h3 className="tile-title">Bulk price update</h3>
          <p className="form-hint">For example, a Caltex price increase of 8% on all lubricants. Every change is saved in price history.</p>
          <Form onSubmit={(e) => { e.preventDefault(); bulkUpdate.mutate() }}>
            <div className="filter-bar">
              <ComboBox id="bcat" titleText="Category" items={categories} itemToString={(c) => c?.label ?? ''} onChange={({ selectedItem }) => setBulk((b) => ({ ...b, categoryId: selectedItem?.id ?? null }))} />
              <ComboBox id="bbrand" titleText="Brand" items={brands.data ?? []} itemToString={(b) => b?.name ?? ''} onChange={({ selectedItem }) => setBulk((b) => ({ ...b, brandId: selectedItem?.id ?? null }))} />
              <Select id="mode" labelText="Change by" value={bulk.mode} onChange={(e) => setBulk((b) => ({ ...b, mode: e.target.value }))}>
                <SelectItem value="percent" text="Percentage" /><SelectItem value="amount" text="Fixed amount (LKR)" />
              </Select>
              <NumberInput id="value" label={bulk.mode === 'percent' ? 'Percent (+/-)' : 'Amount (+/-)'} hideSteppers value={bulk.value} onChange={(_e, { value }) => setBulk((b) => ({ ...b, value: Number(value) }))} />
              <NumberInput id="round" label="Round to (LKR)" hideSteppers min={0} value={bulk.roundTo} onChange={(_e, { value }) => setBulk((b) => ({ ...b, roundTo: Number(value) }))} />
            </div>
            <Checkbox id="applyMin" labelText="Also change minimum prices" checked={bulk.applyToMinPrice} onChange={(_e, { checked }) => setBulk((b) => ({ ...b, applyToMinPrice: checked }))} />
            <TextInput id="reason" labelText="Reason" placeholder="e.g. Caltex price list Nov 2026" value={bulk.reason} onChange={(e) => setBulk((b) => ({ ...b, reason: e.target.value }))} />
            <div className="button-row"><Button type="submit" disabled={bulkUpdate.isPending || (!bulk.categoryId && !bulk.brandId) || bulk.value === 0}>Update prices</Button></div>
            {bulkUpdate.error && <InlineNotification kind="error" title="Not updated" subtitle={errorMessage(bulkUpdate.error)} lowContrast />}
            {bulkUpdate.data && <InlineNotification kind="success" title={`${bulkUpdate.data.updated} products updated`} lowContrast />}
          </Form>
        </Tile>
      </Stack>
    </>
  )
}
