// FR-OCR-02/03: iPhone HEIC photos are converted to JPEG in the browser, and large photos are scaled down
const MAX_EDGE = 2400

export async function prepareInvoiceImage(file: File): Promise<File> {
  let source: Blob = file
  const isHeic = /\.(heic|heif)$/i.test(file.name) || /heic|heif/i.test(file.type)
  if (isHeic) {
    const { default: heic2any } = await import('heic2any')
    const converted = await heic2any({ blob: file, toType: 'image/jpeg', quality: 0.9 })
    source = Array.isArray(converted) ? converted[0] : converted
  }
  if (file.type === 'application/pdf') return file

  // createImageBitmap applies EXIF rotation, so the photo is upright
  const bitmap = await createImageBitmap(source, { imageOrientation: 'from-image' })
  const scale = Math.min(1, MAX_EDGE / Math.max(bitmap.width, bitmap.height))
  const canvas = document.createElement('canvas')
  canvas.width = Math.round(bitmap.width * scale)
  canvas.height = Math.round(bitmap.height * scale)
  canvas.getContext('2d')!.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
  const blob = await new Promise<Blob>((resolve) => canvas.toBlob((b) => resolve(b!), 'image/jpeg', 0.88))
  const name = file.name.replace(/\.[^.]+$/, '') + '.jpg'
  return new File([blob], name, { type: 'image/jpeg' })
}
