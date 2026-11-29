import { useEffect, useMemo, useState, type FormEvent } from 'react'
import {
  Button, ButtonSet, Checkbox, Column, ComboBox, Form, FormGroup, Grid, InlineNotification, Modal,
  NumberInput, Select, SelectItem, Stack, TextArea, TextInput, Tile,
} from '@carbon/react'
import { Add, TrashCan } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { PageHeader } from '../../components/PageHeader'
import { ErrorNotice, PageLoading } from '../../components/States'
import { ApiError, errorMessage } from '../../lib/api'
import { catalogApi, flattenCategories, productCatalogApi, type CatalogItem } from '../catalog/api'
import { CatalogNamePicker } from './CatalogNamePicker'
import { purchasingApi } from '../purchasing/api'
import { AttributeField } from './AttributeField'
import { FilterPicker } from './FilterPicker'
import { VehiclePicker } from './VehiclePicker'
import { PricingSection, pricingBelowCost, soldByOptions } from './PricingSection'
import { filterCatalogApi, filterCodes, filterKindLabel, productsApi, type FilterCatalogItem, type FilterKind, type ProductDetail, type SaveProduct } from './api'
import { OilFilterPricingSection } from './OilFilterPricingSection'
import { getOilFilterCostPercent, getOilFilterMinimumPercent, oilFilterCostPrice, oilFilterMinimumPrice } from './oilFilterPricing'

const empty: SaveProduct = {
  name: '', sku: '', barcode: '', description: '', status: 'Active', productTypeId: null, categoryId: null, brandId: null, supplierId: null, unitId: 1,
  purchaseUnitName: null, purchaseUnitFactor: null, costPrice: 0, sellingPrice: 0, minSellingPrice: null, garagePrice: null,
  isTaxable: false, reorderLevel: 0, reorderQuantity: 0, shelfLocation: '', warrantyMonths: null, attributes: {}, partNumbers: [],
  vehicleIds: [], openingStock: null, openingReference: null, sellUnits: [],
}

function fromDetail(p: ProductDetail): SaveProduct {
  return {
    name: p.name, sku: p.sku, barcode: p.barcode, description: p.description, status: p.status, productTypeId: p.productTypeId,
    categoryId: p.categoryId, brandId: p.brandId, supplierId: p.supplierId, filterCatalogItemId: p.filter?.id ?? null, productCatalogItemId: p.productCatalogItemId, unitId: p.unitId, purchaseUnitName: p.purchaseUnitName, purchaseUnitFactor: p.purchaseUnitFactor,
    costPrice: p.costPrice ?? 0, sellingPrice: p.sellingPrice, minSellingPrice: p.minSellingPrice, garagePrice: p.garagePrice,
    isTaxable: p.isTaxable, reorderLevel: p.reorderLevel, reorderQuantity: p.reorderQuantity, shelfLocation: p.shelfLocation,
    warrantyMonths: p.warrantyMonths, attributes: Object.fromEntries(p.attributes.filter((a) => a.isActive).map((a) => [a.attributeId, a.value])),
    partNumbers: p.partNumbers, vehicleIds: p.vehicles.map((v) => v.id),
    sellUnits: p.sellUnits.map((u) => ({ id: u.id, label: u.label, factor: u.factor, sellingPrice: u.sellingPrice, minSellingPrice: u.minSellingPrice })),
  }
}

const num = (v: number | string | undefined | null) => (v === '' || v == null || Number.isNaN(Number(v)) ? null : Number(v))

export default function ProductFormPage() {
  const { id } = useParams()
  const productId = id ? Number(id) : null
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { isAdmin } = useAuth()

  const existing = useQuery({ queryKey: ['product', productId], queryFn: () => productsApi.get(productId!), enabled: !!productId })
  const types = useQuery({ queryKey: ['productTypes'], queryFn: () => catalogApi.types() })
  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const brands = useQuery({ queryKey: ['brands'], queryFn: catalogApi.brands })
  const suppliers = useQuery({ queryKey: ['suppliers'], queryFn: () => purchasingApi.suppliers() })
  const [supplierMissing, setSupplierMissing] = useState(false)
  const units = useQuery({ queryKey: ['units'], queryFn: catalogApi.units })

  const [form, setForm] = useState<SaveProduct>(empty)
  const [oilFilterMinimumPercent] = useState(getOilFilterMinimumPercent)
  const [oilFilterCostPercent] = useState(getOilFilterCostPercent)
  const [error, setError] = useState<string | null>(null)
  const [confirmType, setConfirmType] = useState(false)
  const [duplicates, setDuplicates] = useState<{ id: number; sku: string; name: string; reason: string }[]>([])

  useEffect(() => {
    if (existing.data) setForm(fromDetail(existing.data))
  }, [existing.data])

  const categories = useMemo(() => flattenCategories(tree.data ?? []), [tree.data])
  const activeCategoryIds = useMemo(() => new Set(categories.map((category) => category.id)), [categories])
  const activeTypes = useMemo(() => (types.data ?? []).filter((productType) => productType.isActive && activeCategoryIds.has(productType.categoryId)), [types.data, activeCategoryIds])
  // Once a category is chosen, only its product types are offered
  const typeChoices = form.categoryId ? activeTypes.filter((t) => t.categoryId === form.categoryId) : activeTypes
  const type = activeTypes.find((t) => t.id === form.productTypeId)
  // Types with names listed under Configuration › Product creation pick the name from that list
  const catalogCounts = useQuery({ queryKey: ['productCatalog', 'counts'], queryFn: productCatalogApi.counts })
  const hasCatalog = !!type && (catalogCounts.data?.some((c) => c.productTypeId === type.id && c.count > 0) ?? false)
  const categoryName = categories.find((c) => c.id === form.categoryId)?.label ?? ''
  const kindText = `${type?.name ?? ''} ${categoryName}`
  // Filters are chosen from the Sakura price list, which already says which vehicles they fit
  const isFilter = /filter|separator/i.test(kindText) || !!form.filterCatalogItemId
  const filterKind: FilterKind | undefined = /a\/?c|aircon|cabin/i.test(kindText) ? 'Cabin' : /fuel/i.test(kindText) ? 'Fuel'
    : /oil/i.test(kindText) ? 'Oil' : /air/i.test(kindText) ? 'Air' : /hydraulic/i.test(kindText) ? 'Hydraulic' : undefined
  const chosenFilter = useQuery({ queryKey: ['filterItem', form.filterCatalogItemId], queryFn: () => filterCatalogApi.get(form.filterCatalogItemId!), enabled: !!form.filterCatalogItemId })
  const isOilFilter = /oil\s*filter/i.test(type?.name ?? '') ||
    (isFilter && (filterKind === 'Oil' || chosenFilter.data?.kind === 'Oil'))
  // Other spare parts fit particular vehicles; show the vehicle picker for them straight away
  const isLubricant = /lubric|oil|fluid|grease|gear/i.test(kindText)
  const fitsVehicles = !isFilter && !isLubricant && (!!type?.hasVehicleCompatibility || /spare|part|brake|clutch|bearing|belt|plug|shock/i.test(kindText))
  const [showVehicles, setShowVehicles] = useState(false)
  const set = <K extends keyof SaveProduct>(key: K, value: SaveProduct[K]) => setForm((f) => ({ ...f, [key]: value }))

  // Fill in what the price list knows; never overwrite what the user already typed
  const applyFilter = (f: FilterCatalogItem | null) => setForm((x) => {
    if (!f) return { ...x, filterCatalogItemId: null }
    const { main, alt } = filterCodes(f)
    const codes = [main, alt].filter((c): c is string => !!c && !x.partNumbers.some((p) => p.partNumber.toUpperCase() === c.toUpperCase()))
    const sakura = brands.data?.find((b) => b.name.toLowerCase() === f.brand.toLowerCase())
    return {
      ...x,
      filterCatalogItemId: f.id,
      name: x.name.trim() ? x.name : `${f.brand} ${filterKindLabel[f.kind].toLowerCase()} ${main}${alt ? ` (${alt})` : ''}`,
      partNumbers: [...x.partNumbers.filter((p) => p.partNumber.trim()), ...codes.map((c) => ({ partNumber: c, kind: 'Alternative' as const }))],
      sellingPrice: x.sellingPrice > 0 || f.listPrice == null ? x.sellingPrice : f.listPrice,
      brandId: x.brandId ?? sakura?.id ?? null,
    }
  })

  const pickCatalog = (i: CatalogItem) => {
    // An oil filter from the Sakura list also brings its filter details (codes, vehicles, list price)
    if (i.filterCatalogItemId) filterCatalogApi.get(i.filterCatalogItemId).then(applyFilter).catch(() => undefined)
    setForm((f) => ({ ...f, name: i.name, productCatalogItemId: i.id, productTypeId: i.productTypeId,
    description: f.description?.trim() || !i.applications ? f.description : `Fits: ${i.applications}`, categoryId: activeTypes.find((t) => t.id === i.productTypeId)?.categoryId ?? f.categoryId }))
  }

  // Coming from the Filter finder ("Register this filter")
  const [searchParams] = useSearchParams()
  const fromFinder = Number(searchParams.get('filter')) || 0
  const [finderApplied, setFinderApplied] = useState(false)
  // Coming from Product creation ("Register")
  const fromCatalog = Number(searchParams.get('catalog')) || 0
  const [catalogApplied, setCatalogApplied] = useState(false)
  const catalogItem = useQuery({ queryKey: ['productCatalog', 'item', fromCatalog], queryFn: () => productCatalogApi.get(fromCatalog), enabled: !productId && fromCatalog > 0 })
  if (catalogItem.data && !catalogApplied && types.data) {
    setCatalogApplied(true)
    pickCatalog(catalogItem.data)
  }
  const finderFilter = useQuery({ queryKey: ['filterItem', fromFinder], queryFn: () => filterCatalogApi.get(fromFinder), enabled: !productId && fromFinder > 0 })
  if (finderFilter.data && !finderApplied && brands.data) {
    setFinderApplied(true)
    applyFilter(finderFilter.data)
  }

  // FR-PR-12: warn about likely duplicates while typing
  useEffect(() => {
    const t = setTimeout(() => {
      const pn = form.partNumbers[0]?.partNumber
      if (form.name.length < 4 && !pn) return
      productsApi.duplicates(form.name, pn, form.brandId, productId ?? undefined).then(setDuplicates).catch(() => undefined)
    }, 500)
    return () => clearTimeout(t)
  }, [form.name, form.partNumbers, form.brandId, productId])

  const save = useMutation({
    mutationFn: (body: SaveProduct) => productsApi.save(productId, body),
    onSuccess: (p) => {
      queryClient.invalidateQueries({ queryKey: ['products'] })
      queryClient.setQueryData(['product', p.id], p)
      navigate(`/products/${p.id}`, { state: { created: !productId } })
    },
    onError: (e) => {
      if (e instanceof ApiError && e.code === 'confirm_type_change') setConfirmType(true)
      else setError(errorMessage(e))
    },
  })

  const submit = (e?: FormEvent, confirmTypeChange = false) => {
    e?.preventDefault()
    setError(null)
    if (!form.supplierId) {
      setSupplierMissing(true)
      setError('Select the supplier for this product.')
      document.getElementById('supplier')?.focus()
      return
    }
    save.mutate({
      ...form,
      confirmTypeChange,
      sku: form.sku || null,
      ...(isOilFilter ? {
        costPrice: oilFilterCostPrice(form.sellingPrice, oilFilterCostPercent),
        minSellingPrice: form.sellingPrice > 0
          ? oilFilterMinimumPrice(form.sellingPrice, oilFilterMinimumPercent)
          : null,
      } : {}),
    })
  }

  const belowCost = pricingBelowCost(isOilFilter
    ? {
      ...form,
      costPrice: oilFilterCostPrice(form.sellingPrice, oilFilterCostPercent),
      minSellingPrice: form.sellingPrice > 0 ? oilFilterMinimumPrice(form.sellingPrice, oilFilterMinimumPercent) : null,
    }
    : form)
  const mainUnit = units.data?.find((u) => u.id === form.unitId)
  const soldBy = soldByOptions(mainUnit)
  const toggleSoldBy = (factor: number, label: string, checked: boolean) => {
    if (checked) {
      const sellingPrice = Math.round(form.sellingPrice * factor * 100) / 100
      const minSellingPrice = form.minSellingPrice == null ? null : Math.round(form.minSellingPrice * factor * 100) / 100
      set('sellUnits', [...form.sellUnits.filter((u) => Math.abs(u.factor - factor) > 1e-9), { label, factor, sellingPrice, minSellingPrice }])
    } else {
      set('sellUnits', form.sellUnits.filter((u) => Math.abs(u.factor - factor) > 1e-9))
    }
  }

  if (productId && existing.isLoading) return <PageLoading />
  if (existing.error) return <ErrorNotice error={existing.error} />

  return (
    <>
      <PageHeader title={productId ? `Edit ${existing.data?.name}` : 'Register product'}
        crumbs={[{ label: 'Products', to: '/products' }]}
        description="Choose a product type first — it decides which attributes the product has." />
      <Form onSubmit={submit} className="form-page">
        <Stack gap={7}>
          {error && <InlineNotification kind="error" title="Could not save" subtitle={error} lowContrast onClose={() => setError(null)} />}
          {duplicates.length > 0 && (
            <InlineNotification kind="warning" lowContrast hideCloseButton title="Possible duplicate"
              subtitle={duplicates.map((d) => `${d.name} (${d.sku}) — ${d.reason}`).join('; ')} />
          )}

          <Tile>
            <FormGroup legendText="Type & identity">
              <Grid narrow>
                <Column sm={4} md={4} lg={8}>
                  <ComboBox id="category" titleText="Category" placeholder="All categories" items={categories} itemToString={(c) => c?.label ?? ''}
                    selectedItem={categories.find((c) => c.id === form.categoryId) ?? null}
                    onChange={({ selectedItem }) => setForm((f) => ({
                      ...f, categoryId: selectedItem?.id ?? null,
                      productTypeId: selectedItem && type && type.categoryId !== selectedItem.id ? null : f.productTypeId,
                    }))} />
                </Column>
                <Column sm={4} md={4} lg={8}>
                  <ComboBox id="type" titleText="Product type" placeholder={form.categoryId ? 'Choose a type in this category' : 'Choose a type'} items={typeChoices}
                    itemToString={(t) => (t ? `${t.name} — ${t.categoryName}` : '')} selectedItem={type ?? null}
                    onChange={({ selectedItem }) => setForm((f) => ({ ...f, productTypeId: selectedItem?.id ?? null, categoryId: selectedItem?.categoryId ?? f.categoryId,
                      // A listed name belongs to its type; choosing another type unlinks it
                      productCatalogItemId: selectedItem?.id === f.productTypeId ? f.productCatalogItemId : null }))} />
                </Column>
                <Column sm={4} md={4} lg={10}>
                  {hasCatalog && type ? (
                    <CatalogNamePicker key={type.id} typeId={type.id} typeName={type.name} value={form.name} onPick={pickCatalog} />
                  ) : (
                    <TextInput id="name" labelText="Product name *" value={form.name} required placeholder="e.g. Havoline ProDS 5W-30 4L"
                      onChange={(e) => setForm((f) => ({ ...f, name: e.target.value, productCatalogItemId: null }))} />
                  )}
                </Column>
                <Column sm={4} md={4} lg={6}>
                  <ComboBox id="supplier" titleText="Supplier *" placeholder="Choose who you buy it from" items={suppliers.data ?? []}
                    itemToString={(s) => s?.name ?? ''} selectedItem={suppliers.data?.find((s) => s.id === form.supplierId) ?? null}
                    invalid={supplierMissing && !form.supplierId} invalidText="Select the supplier"
                    helperText={suppliers.data?.length === 0 ? 'No suppliers yet — add one under Suppliers first' : undefined}
                    onChange={({ selectedItem }) => { set('supplierId', selectedItem?.id ?? null); if (selectedItem) setSupplierMissing(false) }} />
                </Column>
                <Column sm={4} md={4} lg={6}>
                  <ComboBox id="brand" titleText="Brand" items={brands.data ?? []} itemToString={(b) => b?.name ?? ''}
                    selectedItem={brands.data?.find((b) => b.id === form.brandId) ?? null} onChange={({ selectedItem }) => set('brandId', selectedItem?.id ?? null)} />
                </Column>
                <Column sm={4} md={4} lg={5}>
                  <TextInput id="sku" labelText="SKU" helperText="Leave empty to generate (LUB-/SPR-)" value={form.sku ?? ''} onChange={(e) => set('sku', e.target.value)} />
                </Column>
                <Column sm={4} md={4} lg={5}>
                  <TextInput id="barcode" labelText="Barcode / EAN" value={form.barcode ?? ''} onChange={(e) => set('barcode', e.target.value)} />
                </Column>
                <Column sm={4} md={4} lg={6}>
                  <Select id="status" labelText="Status" value={form.status} onChange={(e) => set('status', e.target.value as SaveProduct['status'])}>
                    <SelectItem value="Active" text="Active" /><SelectItem value="Draft" text="Draft" /><SelectItem value="Inactive" text="Inactive" />
                  </Select>
                </Column>
                <Column sm={4} md={8} lg={10}>
                  <TextArea id="description" labelText="Description" rows={2} value={form.description ?? ''} onChange={(e) => set('description', e.target.value)} />
                </Column>
              </Grid>
            </FormGroup>
          </Tile>

          {type && type.attributes.some((a) => a.isActive) && (
            <Tile>
              <FormGroup legendText={`${type.name} attributes`}>
                <Grid narrow>
                  {type.attributes.filter((a) => a.isActive).map((a) => (
                    <Column key={a.id} sm={4} md={4} lg={5}>
                      <AttributeField attribute={a} value={form.attributes[a.id]}
                        onChange={(v) => setForm((f) => ({ ...f, attributes: { ...f.attributes, [a.id]: v } }))} />
                    </Column>
                  ))}
                </Grid>
              </FormGroup>
            </Tile>
          )}

          {isFilter ? (
            <Tile>
              <FormGroup legendText={filterKind ? `${filterKindLabel[filterKind]} from the Sakura list` : 'Filter from the Sakura list'}>
                <FilterPicker kind={filterKind} value={form.filterCatalogItemId ? chosenFilter.data : null} onChange={applyFilter} />
              </FormGroup>
            </Tile>
          ) : fitsVehicles || showVehicles || form.vehicleIds.length > 0 ? (
            <Tile>
              <FormGroup legendText="Compatible vehicles">
                <p className="form-hint">Tick every vehicle this part fits — sellers can then find it by searching the vehicle.</p>
                <VehiclePicker value={form.vehicleIds} onChange={(ids) => set('vehicleIds', ids)} />
              </FormGroup>
            </Tile>
          ) : isLubricant ? null : (
            <div>
              <Button kind="ghost" renderIcon={Add} onClick={() => setShowVehicles(true)}>This part fits specific vehicles — choose them</Button>
            </div>
          )}

          <Tile>
            <FormGroup legendText="Stock">
              <Grid narrow>
                <Column sm={4} md={4} lg={6}>
                  <Select id="unit" labelText="Main stock unit" value={form.unitId ?? ''} onChange={(e) => set('unitId', Number(e.target.value))}>
                    {units.data?.map((u) => <SelectItem key={u.id} value={u.id} text={`${u.name} (${u.symbol})`} />)}
                  </Select>
                </Column>
                <Column sm={4} md={8} lg={10}>
                  <div className="form-hint">Sold by units</div>
                  {mainUnit && <Checkbox id="sold-main" labelText={`1 ${mainUnit.symbol} (main unit)`} checked disabled onChange={() => undefined} />}
                  {soldBy.map((option) => {
                    const checked = form.sellUnits.some((u) => Math.abs(u.factor - option.factor) < 1e-9)
                    return <Checkbox key={option.factor} id={`sold-${option.factor}`} labelText={option.label} checked={checked}
                      onChange={(_e, { checked: next }) => toggleSoldBy(option.factor, option.label, next)} />
                  })}
                </Column>
                <Column sm={4} md={2} lg={4}>
                  <TextInput id="purchaseUnit" labelText="Bought in (optional)" placeholder="e.g. Drum, Box of 24" value={form.purchaseUnitName ?? ''}
                    onChange={(e) => set('purchaseUnitName', e.target.value || null)} />
                </Column>
                <Column sm={4} md={2} lg={4}>
                  <NumberInput id="factor" label="Units per purchase pack" min={0} step={0.001} hideSteppers allowEmpty disabled={!form.purchaseUnitName}
                    helperText="e.g. 210 litres per drum" value={form.purchaseUnitFactor ?? ''} onChange={(_e, { value }) => set('purchaseUnitFactor', num(value))} />
                </Column>
                <Column sm={4} md={2} lg={4}>
                  <TextInput id="location" labelText="Shelf / bin location" value={form.shelfLocation ?? ''} onChange={(e) => set('shelfLocation', e.target.value)} />
                </Column>
                <Column sm={4} md={2} lg={4}>
                  <NumberInput id="reorder" label="Reorder level" min={0} hideSteppers value={form.reorderLevel} onChange={(_e, { value }) => set('reorderLevel', num(value) ?? 0)} />
                </Column>
                <Column sm={4} md={2} lg={4}>
                  <NumberInput id="reorderQty" label="Reorder quantity" min={0} hideSteppers value={form.reorderQuantity} onChange={(_e, { value }) => set('reorderQuantity', num(value) ?? 0)} />
                </Column>
                {(type?.hasWarranty || form.warrantyMonths != null) && (
                  <Column sm={4} md={2} lg={4}>
                    <NumberInput id="warranty" label="Warranty (months)" min={0} hideSteppers allowEmpty value={form.warrantyMonths ?? ''} onChange={(_e, { value }) => set('warrantyMonths', num(value))} />
                  </Column>
                )}
                {!productId && (
                  <>
                    <Column sm={4} md={2} lg={4}>
                      <NumberInput id="opening" label={`Opening stock (${units.data?.find((u) => u.id === form.unitId)?.symbol ?? 'units'})`} min={0} hideSteppers allowEmpty value={form.openingStock ?? ''} onChange={(_e, { value }) => set('openingStock', num(value))} />
                    </Column>
                  </>
                )}
              </Grid>
            </FormGroup>
          </Tile>

          {isOilFilter ? (
            <OilFilterPricingSection
              form={form}
              minimumPercent={oilFilterMinimumPercent}
              costPercent={oilFilterCostPercent}
              mainLabel={mainUnit?.symbol ?? 'unit'}
              isAdmin={isAdmin}
              isNew={!productId}
              currentStock={existing.data?.stockQuantity ?? 0}
              costPrice={oilFilterCostPrice(form.sellingPrice, oilFilterCostPercent)}
              onMrpChange={(mrp) => setForm((current) => ({
                ...current,
                sellingPrice: mrp,
                costPrice: oilFilterCostPrice(mrp, oilFilterCostPercent),
                minSellingPrice: mrp > 0 ? oilFilterMinimumPrice(mrp, oilFilterMinimumPercent) : null,
              }))}
            />
          ) : (
            <PricingSection form={form} set={set} units={units.data ?? []} isAdmin={isAdmin} isNew={!productId} currentStock={existing.data?.stockQuantity ?? 0} />
          )}

          <Tile>
            <FormGroup legendText="Part numbers">
              <Stack gap={4}>
                {form.partNumbers.map((pn, i) => (
                  <div key={i} className="inline-row">
                    <TextInput id={`pn-${i}`} labelText={i === 0 ? 'Part number' : ''} hideLabel={i > 0} value={pn.partNumber}
                      onChange={(e) => set('partNumbers', form.partNumbers.map((x, j) => (j === i ? { ...x, partNumber: e.target.value } : x)))} />
                    <Select id={`pnk-${i}`} labelText={i === 0 ? 'Kind' : ''} hideLabel={i > 0} value={pn.kind}
                      onChange={(e) => set('partNumbers', form.partNumbers.map((x, j) => (j === i ? { ...x, kind: e.target.value as 'Oem' | 'Alternative' } : x)))}>
                      <SelectItem value="Oem" text="OEM" /><SelectItem value="Alternative" text="Alternative" />
                    </Select>
                    <Button kind="ghost" hasIconOnly renderIcon={TrashCan} iconDescription="Remove" onClick={() => set('partNumbers', form.partNumbers.filter((_, j) => j !== i))} />
                  </div>
                ))}
                <Button kind="ghost" size="sm" renderIcon={Add} onClick={() => set('partNumbers', [...form.partNumbers, { partNumber: '', kind: 'Oem' }])}>Add part number</Button>
              </Stack>
            </FormGroup>
          </Tile>

          <ButtonSet>
            <Button kind="secondary" onClick={() => navigate(-1)}>Cancel</Button>
            <Button type="submit" disabled={save.isPending || (belowCost && !isAdmin)}>{save.isPending ? 'Saving…' : productId ? 'Save changes' : 'Register product'}</Button>
          </ButtonSet>
        </Stack>
      </Form>

      <Modal open={confirmType} danger modalHeading="Change product type?" primaryButtonText="Change type" secondaryButtonText="Cancel"
        onRequestClose={() => setConfirmType(false)} onRequestSubmit={() => { setConfirmType(false); submit(undefined, true) }}>
        <p>Some attribute values belong to the old type and will be removed.</p>
      </Modal>
    </>
  )
}
