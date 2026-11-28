import { useState } from 'react'
import { Button, FileUploaderDropContainer, FileUploaderItem, InlineNotification, RadioButton, RadioButtonGroup, TextInput } from '@carbon/react'
import { Upload } from '@carbon/icons-react'
import { useMutation, useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { StatusTag } from '../../components/StatusTag'
import { errorMessage } from '../../lib/api'
import { formatDateTime, formatNumber } from '../../lib/format'
import { priceListApi, type PriceListReader } from './api'

// Upload the latest filter price list; it is read in the background and shown for review before anything changes
export default function PriceListUpdatesPage() {
  const navigate = useNavigate()
  const [file, setFile] = useState<File | null>(null)
  const [brand, setBrand] = useState('Sakura')
  const reader = useQuery({ queryKey: ['priceListReader'], queryFn: priceListApi.reader })
  const [choice, setChoice] = useState<PriceListReader>('auto')
  const history = useQuery({ queryKey: ['priceListImports'], queryFn: priceListApi.list,
    refetchInterval: (q) => (q.state.data?.some((i) => i.status === 'Reading') ? 3000 : false) })
  const send = useMutation({ mutationFn: () => priceListApi.upload(file!, brand, choice), onSuccess: (i) => navigate(`/products/filters/updates/${i.id}`) })
  const agent = reader.data?.agentAvailable ?? false

  return (
    <>
      <PageHeader title="Update filter prices" crumbs={[{ label: 'Filter finder', to: '/products/filters' }]}
        description="Upload the latest price list PDF. You'll see every price change before anything is updated." />

      <section className="price-upload">
        <div className="price-upload__drop">
          {file ? (
            <FileUploaderItem name={file.name} status="edit" iconDescription="Remove file" onDelete={() => setFile(null)} />
          ) : (
            <FileUploaderDropContainer accept={['.pdf', 'application/pdf']} labelText="Drag the price list PDF here, or click to choose it"
              onAddFiles={(_e: unknown, { addedFiles }: { addedFiles: File[] }) => setFile(addedFiles[0] ?? null)} />
          )}
        </div>
        <div className="price-upload__options">
          <TextInput id="pl-brand" labelText="Filter brand" helperText="Prices are matched to this brand's filters" value={brand} onChange={(e) => setBrand(e.target.value)} />
          <RadioButtonGroup legendText="Read the PDF with" name="pl-reader" orientation="vertical" valueSelected={choice} onChange={(v) => setChoice(v as PriceListReader)}>
            <RadioButton id="pl-auto" value="auto" labelText={agent ? 'Automatic — AI agent, built-in reader if it fails' : 'Automatic — built-in reader (AI agent not set up)'} />
            <RadioButton id="pl-agent" value="agent" disabled={!agent} labelText="AI agent (Claude) — reads any price-list layout" />
            <RadioButton id="pl-builtin" value="builtin" labelText="Built-in reader — Sakura layout, works offline" />
          </RadioButtonGroup>
          {!agent && reader.data && (
            <p className="form-hint">To use the AI agent for other layouts, add <code>ANTHROPIC_API_KEY</code> to <code>backend/.env</code> and restart the API.</p>
          )}
          {send.error && <InlineNotification kind="error" title="Not uploaded" subtitle={errorMessage(send.error)} lowContrast hideCloseButton />}
          <Button renderIcon={Upload} disabled={!file || !brand.trim() || send.isPending} onClick={() => send.mutate()}>
            {send.isPending ? 'Uploading…' : 'Upload and read'}
          </Button>
        </div>
      </section>

      <SimpleTable title="Price list uploads" rows={history.data} loading={history.isLoading} rowKey={(i) => i.id}
        onRowClick={(i) => navigate(`/products/filters/updates/${i.id}`)} emptyText="No price lists uploaded yet."
        columns={[
          { key: 'd', header: 'Uploaded', render: (i) => <>{formatDateTime(i.createdAt)}<div className="cell-sub">{i.uploadedBy}</div></> },
          { key: 'f', header: 'File', render: (i) => <>{i.fileName}<div className="cell-sub">{i.brand}{i.edition && ` · from ${i.edition}`}</div></> },
          { key: 'r', header: 'Read by', render: (i) => i.reader ?? '—' },
          { key: 'n', header: 'Filters', align: 'end', render: (i) => (i.rowCount ? formatNumber(i.rowCount) : '—') },
          { key: 's', header: 'Status', render: (i) => <StatusTag status={i.status} /> },
          { key: 'x', header: 'Result', render: (i) => <span className="cell-sub">{i.appliedSummary ?? i.error ?? (i.status === 'Ready' ? 'Waiting for your review' : '')}</span> },
        ]} />
    </>
  )
}
