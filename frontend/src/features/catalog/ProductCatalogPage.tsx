import { useState } from 'react'
import { Button, Checkbox, ComboBox, Dropdown, InlineNotification, Modal, Search, Stack, Tag, TextArea, TextInput } from '@carbon/react'
import { Add } from '@carbon/icons-react'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { RowActions } from '../../components/RowActions'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { useDebounced } from '../../components/useDebounced'
import { errorMessage } from '../../lib/api'
import { formatNumber } from '../../lib/format'
import { catalogApi, flattenCategories, productCatalogApi, type CatalogItem, type SaveCatalogItem } from './api'

const blank: SaveCatalogItem = { productTypeId: 0, name: '', code: null, applications: null, packSize: null, packUnit: null, wholesalePrice: null, retailPrice: null, isActive: true }

// Configuration › Product creation: choose a product type, then list the product names under it.
// Product registration offers these names as a searchable list once the type is chosen.
export default function ProductCatalogPage() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [params, setParams] = useSearchParams()
  const typeId = Number(params.get('type')) || undefined
  const categoryId = Number(params.get('category')) || undefined
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search.trim(), 250)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(50)
  const [editing, setEditing] = useState<{ id: number | null; form: SaveCatalogItem } | null>(null)

  const types = useQuery({ queryKey: ['productTypes'], queryFn: () => catalogApi.types() })
  const tree = useQuery({ queryKey: ['categories'], queryFn: () => catalogApi.tree() })
  const categoryItems = [{ id: 0, label: 'All categories' }, ...flattenCategories(tree.data ?? [])]
  const counts = useQuery({ queryKey: ['productCatalog', 'counts'], queryFn: productCatalogApi.counts })
  const list = useQuery({
    queryKey: ['productCatalog', categoryId, typeId, debounced, page, pageSize],
    queryFn: () => productCatalogApi.list({ categoryId, productTypeId: typeId, search: debounced, includeInactive: true, page, pageSize }),
    placeholderData: keepPreviousData,
  })
  const count = (id: number) => counts.data?.find((c) => c.productTypeId === id)?.count ?? 0
  const typeItems = (types.data ?? []).filter((t) => t.isActive)
  // The type filter only offers the chosen category's types
  const typeChoices = categoryId ? typeItems.filter((t) => t.categoryId === categoryId) : typeItems
  const selectedType = typeItems.find((t) => t.id === typeId) ?? null
  const selectedCategory = categoryItems.find((c) => c.id === categoryId)
  const filter = (next: { category?: number; type?: number }) => {
    setPage(1)
    setParams(Object.fromEntries(Object.entries(next).filter(([, v]) => v).map(([k, v]) => [k, String(v)])))
  }

  const save = useMutation({
    mutationFn: () => productCatalogApi.save(editing!.id, editing!.form),
    onSuccess: () => { setEditing(null); queryClient.invalidateQueries({ queryKey: ['productCatalog'] }) },
  })
  const remove = useConfirmDelete<CatalogItem>({ what: 'product', name: (i) => i.name, remove: (i) => productCatalogApi.remove(i.id), invalidate: ['productCatalog'],
    note: 'Products already registered with this name are not affected.' })
  const setForm = (patch: Partial<SaveCatalogItem>) => setEditing((e) => (e ? { ...e, form: { ...e.form, ...patch } } : e))
  const edit = (i: CatalogItem) => setEditing({ id: i.id, form: { productTypeId: i.productTypeId, name: i.name, code: i.code, applications: i.applications, packSize: i.packSize, packUnit: i.packUnit, wholesalePrice: i.wholesalePrice, retailPrice: i.retailPrice, isActive: i.isActive } })
  const form = editing?.form

  return (
    <>
      <PageHeader title="Product creation" description="Choose a product type and add the product names under it. When registering a product, you pick the name from this list."
        actions={<Button renderIcon={Add} onClick={() => { save.reset(); setEditing({ id: null, form: { ...blank, productTypeId: typeId ?? (typeChoices.length === 1 ? typeChoices[0].id : 0) } }) }}>Add product</Button>} />

      <div className="filter-bar catalog-filters">
        <Dropdown id="catalog-category" titleText="Category" label="All categories" items={categoryItems} itemToString={(c) => c?.label ?? ''}
          selectedItem={selectedCategory ?? categoryItems[0]}
          onChange={({ selectedItem }) => filter({ category: selectedItem?.id || undefined, type: selectedType && selectedType.categoryId === selectedItem?.id ? selectedType.id : undefined })} />
        <ComboBox id="catalog-type" titleText="Product type" placeholder={selectedCategory ? `All ${selectedCategory.label} types` : 'All product types'} items={typeChoices}
          itemToString={(t) => (t ? `${t.name} (${count(t.id)})` : '')} selectedItem={selectedType}
          onChange={({ selectedItem }) => filter({ category: selectedItem?.categoryId ?? categoryId, type: selectedItem?.id })} />
        <Search id="catalog-search" labelText="Search" placeholder="Search product name, code or vehicle" size="lg" value={search}
          onChange={(e) => { setSearch(e.target.value); setPage(1) }} />
      </div>

      <SimpleTable size="sm" rows={list.data?.items} loading={list.isLoading} rowKey={(i) => i.id}
        emptyText={debounced ? 'No product matches your search.' : selectedType ? `No products under ${selectedType.name} yet.` : 'No products yet.'}
        title={selectedType ? selectedType.name : selectedCategory ? `All ${selectedCategory.label} products` : 'All products'}
        description={list.data && `${formatNumber(list.data.total)} ${list.data.total === 1 ? 'product' : 'products'}${selectedType ? ` · ${selectedType.categoryName}` : ''}`}
        footer={list.data && list.data.total > pageSize && <Pager page={page} pageSize={pageSize} total={list.data.total} onChange={(p, s) => { setPage(p); setPageSize(s) }} />}
        columns={[
          { key: 'n', header: 'Product name', render: (i) => <><strong>{i.name}</strong>{!i.isActive && <Tag size="sm" type="cool-gray">Inactive</Tag>}{i.code && <div className="cell-sub">{i.code}</div>}</> },
          ...(selectedType ? [] : [{ key: 't', header: 'Product type', render: (i: CatalogItem) => <>{i.productTypeName}<div className="cell-sub">{i.categoryName}</div></> }]),
          { key: 'v', header: 'Matching vehicles', render: (i) => (i.applications ? <span className="catalog-vehicles">{i.applications}</span> : <span className="cell-sub">—</span>) },
          { key: 's', header: 'Registered', render: (i) => (i.registered ? <Tag size="sm" type="green">Registered</Tag>
            : <Button kind="ghost" size="sm" onClick={() => navigate(`/products/new?catalog=${i.id}`)}>Register</Button>) },
          { key: 'x', header: '', width: '7rem', render: (i) => <RowActions name={i.name} onEdit={() => { save.reset(); edit(i) }} onDelete={() => remove.ask(i)} /> },
        ]} />
      {remove.modal}

      <Modal open={!!editing} modalHeading={editing?.id ? 'Edit product' : 'Add product'} primaryButtonText={editing?.id ? 'Update product' : 'Add product'}
        secondaryButtonText="Cancel" primaryButtonDisabled={!form?.productTypeId || !form?.name.trim() || save.isPending}
        onRequestClose={() => setEditing(null)} onRequestSubmit={() => save.mutate()}>
        {form && (
          <Stack gap={5}>
            {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
            <ComboBox id="ci-type" titleText="Product type *" placeholder="Choose the product type" items={typeItems}
              itemToString={(t) => (t ? `${t.name} — ${t.categoryName}` : '')} selectedItem={typeItems.find((t) => t.id === form.productTypeId) ?? null}
              onChange={({ selectedItem }) => setForm({ productTypeId: selectedItem?.id ?? 0 })} />
            <TextInput id="ci-name" labelText="Product name *" placeholder="e.g. CX Delo Gold Ultra 15W-40 (5L)" value={form.name} onChange={(e) => setForm({ name: e.target.value })} />
            <TextArea id="ci-vehicles" labelText="Matching vehicles" rows={2} placeholder="e.g. TOYOTA HIACE, COROLLA AE100 — leave empty if it isn't vehicle-specific"
              value={form.applications ?? ''} onChange={(e) => setForm({ applications: e.target.value || null })} />
            <Checkbox id="ci-active" labelText="Active — show it when registering products" checked={form.isActive} onChange={(_e, { checked }) => setForm({ isActive: checked })} />
          </Stack>
        )}
      </Modal>
    </>
  )
}
