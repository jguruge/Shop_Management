import { useEffect, useId, useRef, useState } from 'react'
import { InlineNotification } from '@carbon/react'

interface Props {
  onScan: (text: string) => void
  paused?: boolean
}

// FR-QR-20: rear camera by default; USB/Bluetooth scanners type into the code box instead
export function QrScanner({ onScan, paused }: Props) {
  const id = 'qr-' + useId().replace(/:/g, '')
  const [error, setError] = useState<string | null>(null)
  const onScanRef = useRef(onScan)
  const pausedRef = useRef(paused)
  useEffect(() => {
    onScanRef.current = onScan
    pausedRef.current = paused
  }, [onScan, paused])

  useEffect(() => {
    let scanner: import('html5-qrcode').Html5Qrcode | null = null
    let stopped = false
    let last = ''
    let lastAt = 0

    import('html5-qrcode').then(({ Html5Qrcode, Html5QrcodeSupportedFormats }) => {
      if (stopped) return
      scanner = new Html5Qrcode(id, {
        formatsToSupport: [Html5QrcodeSupportedFormats.QR_CODE, Html5QrcodeSupportedFormats.EAN_13, Html5QrcodeSupportedFormats.CODE_128],
        verbose: false,
      })
      scanner
        .start({ facingMode: 'environment' }, { fps: 10, qrbox: { width: 240, height: 240 } }, (text) => {
          const now = Date.now()
          if (pausedRef.current || (text === last && now - lastAt < 2500)) return
          last = text
          lastAt = now
          onScanRef.current(text)
        }, () => undefined)
        .catch((e: unknown) => setError(e instanceof Error ? e.message : 'Camera not available. Allow camera access, or type the code.'))
    })

    return () => {
      stopped = true
      if (scanner?.isScanning) scanner.stop().catch(() => undefined)
    }
  }, [id])

  return (
    <div className="qr-scanner">
      <div id={id} className="qr-scanner__view" />
      {error && <InlineNotification kind="warning" title="Camera" subtitle={error} lowContrast hideCloseButton />}
    </div>
  )
}
