// A QR label holds a URL like https://shop/p/K7X2M9QF; a barcode holds the EAN
export function codeFromScan(text: string) {
  const trimmed = text.trim()
  const match = trimmed.match(/\/p\/([A-Za-z0-9]+)\/?$/)
  return match ? match[1] : trimmed
}
