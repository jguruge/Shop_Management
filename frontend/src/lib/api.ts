import { tokens } from './tokens'

const BASE_URL = import.meta.env.VITE_API_BASE_URL

export const UNAUTHORIZED_EVENT = 'auth:unauthorized'

export class ApiError extends Error {
  status: number
  code?: string | null

  constructor(message: string, status: number, code?: string | null) {
    super(message)
    this.status = status
    this.code = code
  }
}

type Scalar = string | number | boolean | null | undefined
type Query = Record<string, Scalar | Scalar[]>

interface RequestOptions {
  method?: string
  body?: unknown
  query?: Query
  form?: FormData
  signal?: AbortSignal
}

export function buildUrl(path: string, query?: Query) {
  const url = new URL(BASE_URL + path, window.location.origin)
  for (const [key, value] of Object.entries(query ?? {})) {
    for (const v of Array.isArray(value) ? value : [value]) {
      if (v !== undefined && v !== null && v !== '') url.searchParams.append(key, String(v))
    }
  }
  return url.toString()
}

let refreshing: Promise<boolean> | null = null

// One refresh at a time; concurrent 401s wait for the same attempt
async function refreshTokens(): Promise<boolean> {
  const refresh = tokens.refresh()
  if (!refresh) return false
  refreshing ??= fetch(buildUrl('/auth/refresh'), {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ refreshToken: refresh }),
  })
    .then(async (r) => {
      if (!r.ok) return false
      const data = await r.json()
      tokens.set(data.accessToken, data.refreshToken)
      return true
    })
    .catch(() => false)
    .finally(() => {
      refreshing = null
    })
  return refreshing
}

async function send(path: string, options: RequestOptions, retry = true): Promise<Response> {
  const access = tokens.access()
  const headers: Record<string, string> = {}
  if (access) headers.Authorization = `Bearer ${access}`
  if (options.body !== undefined) headers['Content-Type'] = 'application/json'

  const response = await fetch(buildUrl(path, options.query), {
    method: options.method ?? 'GET',
    headers,
    body: options.form ?? (options.body !== undefined ? JSON.stringify(options.body) : undefined),
    signal: options.signal,
  })

  if (response.status === 401 && retry && access && !path.startsWith('/auth/')) {
    if (await refreshTokens()) return send(path, options, false)
    tokens.clear()
    window.dispatchEvent(new Event(UNAUTHORIZED_EVENT))
  }

  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new ApiError(problem?.detail ?? `Request failed (${response.status})`, response.status, problem?.code)
  }
  return response
}

export async function api<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await send(path, options)
  if (response.status === 204 || response.headers.get('content-length') === '0') return undefined as T
  const type = response.headers.get('content-type') ?? ''
  return (type.includes('json') ? response.json() : response.text()) as Promise<T>
}

export const get = <T>(path: string, query?: Query) => api<T>(path, { query })
export const post = <T>(path: string, body?: unknown, query?: Query) => api<T>(path, { method: 'POST', body: body ?? {}, query })
export const put = <T>(path: string, body?: unknown) => api<T>(path, { method: 'PUT', body })
export const del = (path: string) => api<void>(path, { method: 'DELETE' })

export async function upload<T>(path: string, file: File | Blob, filename?: string, query?: Query) {
  const form = new FormData()
  form.append('file', file, filename ?? (file instanceof File ? file.name : 'upload'))
  return api<T>(path, { method: 'POST', form, query })
}

export async function fetchBlob(path: string, query?: Query, body?: unknown) {
  const response = await send(path, { method: body ? 'POST' : 'GET', query, body })
  return response.blob()
}

// Opens a PDF (receipt, label, report) in a new tab
export async function openPdf(path: string, query?: Query, body?: unknown) {
  const tab = window.open('', '_blank')
  if (tab) {
    tab.document.write(`<!doctype html>
      <html><head><title>Preparing PDF</title>
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <style>
          body{margin:0;font:16px system-ui,sans-serif;color:#161616;background:#f4f4f4}
          main{max-width:34rem;margin:15vh auto;padding:2rem;background:#fff;border:1px solid #ddd}
          .spinner{width:1.5rem;height:1.5rem;border:3px solid #d0d0d0;border-top-color:#4a6aad;border-radius:50%;animation:spin .8s linear infinite}
          .status{display:flex;align-items:center;gap:.8rem;font-weight:600}
          @keyframes spin{to{transform:rotate(360deg)}}
        </style></head><body><main role="status" aria-live="polite">
          <div class="status"><span class="spinner" aria-hidden="true"></span>Preparing your PDF…</div>
          <p>Large print jobs can take a little while. This tab will open the PDF when it is ready.</p>
        </main></body></html>`)
    tab.document.close()
  }
  try {
    const blob = await fetchBlob(path, query, body)
    const url = URL.createObjectURL(blob)
    if (tab) tab.location.href = url
    else window.location.href = url
    setTimeout(() => URL.revokeObjectURL(url), 60_000)
  } catch (error) {
    tab?.close()
    throw error
  }
}

export async function download(path: string, filename: string, query?: Query) {
  const blob = await fetchBlob(path, query)
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = filename
  a.click()
  URL.revokeObjectURL(url)
}

export function errorMessage(error: unknown) {
  return error instanceof Error ? error.message : 'Something went wrong'
}
