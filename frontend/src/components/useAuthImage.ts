import { useEffect, useState } from 'react'
import { fetchBlob } from '../lib/api'

// <img> can't send the bearer token, so protected images are fetched as blobs
export function useAuthImage(path: string | null, version?: unknown) {
  const [url, setUrl] = useState<string | null>(null)
  useEffect(() => {
    if (!path) return
    let objectUrl: string | null = null
    let cancelled = false
    fetchBlob(path).then((blob) => {
      if (cancelled) return
      objectUrl = URL.createObjectURL(blob)
      setUrl(objectUrl)
    }).catch(() => setUrl(null))
    return () => {
      cancelled = true
      if (objectUrl) URL.revokeObjectURL(objectUrl)
    }
  }, [path, version])
  return path ? url : null
}
