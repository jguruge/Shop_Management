import { useState } from 'react'
import { Button, FileUploaderDropContainer, InlineLoading, InlineNotification, Stack, Tile } from '@carbon/react'
import { Camera, Edit } from '@carbon/icons-react'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { errorMessage } from '../../lib/api'
import { prepareInvoiceImage } from '../../lib/images'
import { purchasingApi } from './api'

// srs/08 §8.2: photo (HEIC/JPG/PNG) or PDF → OCR in the background → review screen
export default function UploadInvoicePage() {
  const navigate = useNavigate()
  const [busy, setBusy] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const handle = async (file: File | undefined, runOcr = true) => {
    if (!file) return
    setError(null)
    try {
      setBusy(/heic|heif/i.test(file.name + file.type) ? 'Converting iPhone photo…' : 'Preparing image…')
      const prepared = await prepareInvoiceImage(file)
      setBusy('Uploading…')
      const result = await purchasingApi.uploadDocument(prepared, runOcr)
      if (result.duplicate && result.purchaseInvoiceId) {
        setBusy(null)
        setError('This invoice image was already uploaded.')
        return navigate(`/purchasing/invoices/${result.purchaseInvoiceId}`)
      }
      navigate(`/purchasing/invoices/new?doc=${result.documentId}`)
    } catch (e) {
      setError(errorMessage(e))
      setBusy(null)
    }
  }

  return (
    <>
      <PageHeader title="Upload supplier invoice" crumbs={[{ label: 'Purchase invoices', to: '/purchasing/invoices' }]}
        description="Take a photo of the invoice. The system reads it and fills the purchase invoice; you check and post." />
      <Stack gap={6}>
        {error && <InlineNotification kind="warning" title={error} lowContrast onClose={() => setError(null)} />}
        <Tile className="upload-tile">
          {busy ? <InlineLoading description={busy} /> : (
            <Stack gap={5}>
              <FileUploaderDropContainer labelText="Drag the invoice photo or PDF here, or click to choose (HEIC, JPG, PNG, PDF · max 15 MB)"
                accept={['image/jpeg', 'image/png', 'image/webp', 'image/heic', 'image/heif', '.heic', '.heif', 'application/pdf']}
                onAddFiles={(_e, { addedFiles }) => handle(addedFiles[0])} />
              <label className="cds--btn cds--btn--primary camera-button">
                <Camera size={16} /> Take photo with camera
                <input type="file" accept="image/*" capture="environment" hidden onChange={(e) => handle(e.target.files?.[0])} />
              </label>
            </Stack>
          )}
        </Tile>
        <div>
          <p className="form-hint">No photo, or OCR not working? Enter the invoice by hand — only the required fields are shown.</p>
          <Button kind="tertiary" renderIcon={Edit} onClick={() => navigate('/purchasing/invoices/new')}>Enter manually</Button>
        </div>
      </Stack>
    </>
  )
}
