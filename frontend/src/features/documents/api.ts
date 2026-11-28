import { api, del, get, post, put } from '../../lib/api'
import type { Paged } from '../../lib/types'

export type DocumentKind = 'Pdf' | 'Image' | 'Other'
export interface ShopDocument {
  id: number; name: string; notes: string | null; categoryId: number | null; categoryName: string | null; fileName: string; contentType: string; sizeBytes: number; kind: DocumentKind
  // PDFs, images and text open inside the app; other files are downloaded
  canPreview: boolean; createdAt: string; uploadedBy: string | null; updatedAt: string | null
}

export const documentsApi = {
  list: (q: { search?: string; kind?: DocumentKind; categoryId?: number; page?: number; pageSize?: number }) => get<Paged<ShopDocument>>('/documents', { ...q }),
  upload: (name: string, notes: string, categoryId: number, file: File) => {
    const form = new FormData()
    form.append('name', name)
    form.append('categoryId', String(categoryId))
    form.append('notes', notes)
    form.append('file', file, file.name)
    return api<ShopDocument>('/documents', { method: 'POST', form })
  },
  update: (id: number, body: { name: string; notes: string | null; categoryId: number }) => put<ShopDocument>(`/documents/${id}`, body),
  remove: (id: number) => del(`/documents/${id}`),
  filePath: (id: number) => `/documents/${id}/file`,
  categories: () => get<DocumentCategory[]>('/documents/categories'),
  saveCategory: (id: number | null, body: { name: string; displayOrder?: number }) =>
    (id ? put<DocumentCategory>(`/documents/categories/${id}`, body) : post<DocumentCategory>('/documents/categories', body)),
  removeCategory: (id: number) => del(`/documents/categories/${id}`),
}

export interface DocumentCategory { id: number; name: string; displayOrder: number; documentCount: number }

export const formatSize = (bytes: number) =>
  bytes < 1024 ? `${bytes} B` : bytes < 1024 * 1024 ? `${(bytes / 1024).toFixed(0)} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`
