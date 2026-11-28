import { useState, type FormEvent } from 'react'
import { Button, Form, Stack, TextInput, Tile } from '@carbon/react'
import { Search } from '@carbon/icons-react'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { QrScanner } from '../../components/QrScanner'
import { codeFromScan } from '../../lib/scan'

export default function ScanPage() {
  const navigate = useNavigate()
  const [code, setCode] = useState('')
  const open = (value: string) => navigate(`/p/${encodeURIComponent(codeFromScan(value))}`)
  const submit = (e: FormEvent) => {
    e.preventDefault()
    if (code.trim()) open(code)
  }
  return (
    <>
      <PageHeader title="Scan QR" description="Point the camera at a product label, or type / scan the code." />
      <Stack gap={6} className="scan-page">
        <Tile><QrScanner onScan={open} /></Tile>
        <Form onSubmit={submit} className="inline-row">
          <TextInput id="code" labelText="QR code, barcode, SKU or part number" value={code} onChange={(e) => setCode(e.target.value)} autoFocus />
          <Button type="submit" renderIcon={Search}>Find</Button>
        </Form>
      </Stack>
    </>
  )
}
