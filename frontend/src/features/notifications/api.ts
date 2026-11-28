import { get, post } from '../../lib/api'

export interface Notification { id: number; type: string; title: string; body: string | null; link: string | null; isRead: boolean; createdAt: string }

export const notificationsApi = {
  list: () => get<{ items: Notification[]; unread: number }>('/notifications'),
  read: (id: number) => post<void>(`/notifications/${id}/read`),
  readAll: () => post<void>('/notifications/read-all'),
}
