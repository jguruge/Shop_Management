export interface Product {
  id: number
  name: string
  sku: string | null
  price: number
  stockQuantity: number
  categoryId: number | null
  description: string | null
  costPrice: number
  minimumPrice: number
  maximumPrice: number
  supplierId: number | null
  supplierName: string | null
}

export type CreateProductRequest = Omit<Product, 'id' | 'supplierName'>

export interface Supplier {
  id: number
  name: string
  phone: string | null
  email: string | null
  address: string | null
}
