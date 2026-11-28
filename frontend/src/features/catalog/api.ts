import { del, get, post, put } from '../../lib/api'
import type { Paged } from '../../lib/types'

export type AttributeDataType = 'Text' | 'Number' | 'Decimal' | 'Boolean' | 'Date' | 'Select' | 'MultiSelect'
export const attributeDataTypes: AttributeDataType[] = ['Text', 'Number', 'Decimal', 'Boolean', 'Date', 'Select', 'MultiSelect']
export type BrandKind = 'Genuine' | 'Aftermarket' | 'Lubricant' | 'Other'

export interface Category {
  id: number; name: string; description: string | null; parentId: number | null; displayOrder: number; isActive: boolean
  productCount: number; children: Category[]
}
export interface SaveCategory { name: string; description?: string | null; parentId: number | null; displayOrder: number; isActive: boolean }

export interface Attribute {
  id: number; name: string; code: string; dataType: AttributeDataType; unit: string | null; options: string[]
  isRequired: boolean; isSearchable: boolean; showOnQr: boolean; showOnLabel: boolean; displayOrder: number
  minValue: number | null; maxValue: number | null; pattern: string | null; isActive: boolean
}
export type SaveAttribute = Omit<Attribute, 'id' | 'displayOrder' | 'code'> & { code?: string | null }

export interface ProductType {
  id: number; name: string; description: string | null; categoryId: number; categoryName: string; tracksExpiry: boolean
  hasWarranty: boolean; hasVehicleCompatibility: boolean; isActive: boolean; productCount: number; attributes: Attribute[]
}
export type SaveProductType = Pick<ProductType, 'name' | 'description' | 'categoryId' | 'tracksExpiry' | 'hasWarranty' | 'hasVehicleCompatibility' | 'isActive'>

export interface Brand { id: number; name: string; kind: BrandKind; country: string | null; isActive: boolean }
export interface Unit { id: number; name: string; symbol: string; allowsDecimal: boolean }
export interface Vehicle { id: number; make: string; model: string; yearFrom: number | null; yearTo: number | null; engineCode: string | null; fuelType: string | null; label: string }

export interface CatalogItem {
  id: number; productTypeId: number; productTypeName: string; categoryName: string; name: string; code: string | null; applications: string | null
  packSize: number | null; packUnit: string | null; wholesalePrice: number | null; retailPrice: number | null; isActive: boolean; source: string | null; registered: boolean
  filterCatalogItemId: number | null
}
export type SaveCatalogItem = Omit<CatalogItem, 'id' | 'productTypeName' | 'categoryName' | 'source' | 'registered' | 'filterCatalogItemId'>

// Configuration › Product creation: product names per product type
export const productCatalogApi = {
  list: (q: { categoryId?: number; productTypeId?: number; search?: string; includeInactive?: boolean; notRegistered?: boolean; page?: number; pageSize?: number }) => get<Paged<CatalogItem>>('/product-catalog', { ...q }),
  counts: () => get<{ productTypeId: number; count: number }[]>('/product-catalog/counts'),
  get: (id: number) => get<CatalogItem>(`/product-catalog/${id}`),
  save: (id: number | null, body: SaveCatalogItem) => (id ? put<CatalogItem>(`/product-catalog/${id}`, body) : post<CatalogItem>('/product-catalog', body)),
  remove: (id: number) => del(`/product-catalog/${id}`),
}

// Bearing / Joint / Brake washer finder: parts listed under Product creation, searched by part number or vehicle
export type FinderFamily = 'bearings' | 'joints' | 'washers'
export interface FinderProduct { id: number; name: string; sku: string; stock: number; unit: string | null; sellingPrice: number }
export interface CatalogFinderItem { id: number; name: string; code: string | null; brand: string | null; group: string; applications: string | null; products: FinderProduct[] }
export const catalogFinderApi = {
  search: (family: FinderFamily, q: { search?: string; group?: string; page?: number; pageSize?: number }) =>
    get<Paged<CatalogFinderItem>>(`/product-catalog/finder/${family}`, { ...q }),
  groups: (family: FinderFamily) => get<{ group: string; count: number }[]>(`/product-catalog/finder/${family}/groups`),
}

export const catalogApi = {
  tree: (includeInactive = false) => get<Category[]>('/categories/tree', { includeInactive }),
  saveCategory: (id: number | null, body: SaveCategory) => (id ? put<{ id: number }>(`/categories/${id}`, body) : post<{ id: number }>('/categories', body)),
  deleteCategory: (id: number) => del(`/categories/${id}`),
  deleteBrand: (id: number) => del(`/brands/${id}`),
  deleteUnit: (id: number) => del(`/units/${id}`),
  deleteVehicle: (id: number) => del(`/vehicles/${id}`),

  types: (includeInactive = false) => get<ProductType[]>('/product-types', { includeInactive }),
  type: (id: number) => get<ProductType>(`/product-types/${id}`),
  saveType: (id: number | null, body: SaveProductType) => (id ? put<ProductType>(`/product-types/${id}`, body) : post<ProductType>('/product-types', body)),
  cloneType: (id: number) => post<ProductType>(`/product-types/${id}/clone`),
  deleteType: (id: number) => del(`/product-types/${id}`),
  saveAttribute: (typeId: number, id: number | null, body: SaveAttribute) =>
    id ? put<Attribute>(`/product-types/${typeId}/attributes/${id}`, body) : post<Attribute>(`/product-types/${typeId}/attributes`, body),
  deleteAttribute: (typeId: number, id: number) => del(`/product-types/${typeId}/attributes/${id}`),
  reorderAttributes: (typeId: number, attributeIds: number[]) => put<void>(`/product-types/${typeId}/attributes/order`, { attributeIds }),

  brands: () => get<Brand[]>('/brands'),
  saveBrand: (id: number | null, body: Omit<Brand, 'id'>) => (id ? put<Brand>(`/brands/${id}`, body) : post<Brand>('/brands', body)),
  units: () => get<Unit[]>('/units'),
  saveUnit: (id: number | null, body: Omit<Unit, 'id'>) => (id ? put<Unit>(`/units/${id}`, body) : post<Unit>('/units', body)),
  vehicles: (search?: string) => get<Vehicle[]>('/vehicles', { search }),
  saveVehicle: (id: number | null, body: Omit<Vehicle, 'id' | 'label'>) => (id ? put<Vehicle>(`/vehicles/${id}`, body) : post<Vehicle>('/vehicles', body)),
}

// Flattens the tree for dropdowns: "Lubricants › Engine Oil › Diesel"
export function flattenCategories(tree: Category[], prefix = ''): { id: number; label: string; depth: number }[] {
  return tree.filter((c) => c.isActive).flatMap((c) => {
    const label = prefix ? `${prefix} › ${c.name}` : c.name
    return [{ id: c.id, label, depth: prefix.split('›').length - (prefix ? 0 : 1) }, ...flattenCategories(c.children, label)]
  })
}
