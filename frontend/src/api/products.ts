import { apiRequest } from './client'
import type { CreateProductRequest, Product, Supplier } from '../types/product'

export const productsApi = {
  getAll: () => apiRequest<Product[]>('/products'),
  getById: (id: number) => apiRequest<Product>(`/products/${id}`),
  create: (data: CreateProductRequest) =>
    apiRequest<Product>('/products', { method: 'POST', body: JSON.stringify(data) }),
  remove: (id: number) => apiRequest<void>(`/products/${id}`, { method: 'DELETE' }),
}

export const suppliersApi = {
  getAll: () => apiRequest<Supplier[]>('/suppliers'),
  create: (data: Omit<Supplier, 'id'>) =>
    apiRequest<Supplier>('/suppliers', { method: 'POST', body: JSON.stringify(data) }),
}
