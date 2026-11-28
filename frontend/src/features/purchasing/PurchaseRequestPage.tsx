import { useEffect, useState } from 'react'
import {
  Button, ButtonSet, Column, ComboBox, Grid, InlineNotification, NumberInput, Stack, Table, TableBody,
  TableCell, TableHead, TableHeader, TableRow, Tag, TextArea, TextInput, Tile,
} from '@carbon/react'
import { Close, DocumentDownload, DocumentPdf, Email, Send, Share, TrashCan } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useParams } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { ErrorNotice, PageLoading } from '../../components/States'
import { StatusTag } from '../../components/StatusTag'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { download, errorMessage, fetchBlob, get, openPdf } from '../../lib/api'
import { formatDate, formatDateTime, formatNumber, todayIso, whatsAppLink } from '../../lib/format'
import { ItemFinder, itemKey, type FoundItem } from './ItemFinder'
import { purchaseRequestsApi, purchasingApi, type PurchaseRequestDetail, type SavePurchaseRequestLine } from './api'

interface Line extends SavePurchaseRequestLine { key: number; itemCode: string | null; stock: number | null }

let nextKey = 1

export default function PurchaseRequestPage() {
  const { id } = useParams()
  const requestId = id && id !== 'new' ? Number(id) : null
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const existing = useQuery({ queryKey: ['purchaseRequest', requestId], queryFn: () => purchaseRequestsApi.get(requestId!), enabled: !!requestId })
  const suppliers = useQuery({ queryKey: ['suppliers'], queryFn: () => purchasingApi.suppliers() })
  const settings = useQuery({ queryKey: ['settings'], queryFn: () => get<{ shop: { name: string } }>('/settings'), staleTime: 300_000 })

  const [supplierId, setSupplierId] = useState<number | null>(null)
  const [requestDate, setRequestDate] = useState(todayIso())
  const [neededBy, setNeededBy] = useState('')
  const [notes, setNotes] = useState('')
  const [lines, setLines] = useState<Line[]>([])
  const [error, setError] = useState<string | null>(null)
  const [shareNote, setShareNote] = useState<string | null>(null)

  const d = existing.data
  useEffect(() => {
    if (!d) return
    setSupplierId(d.supplierId); setRequestDate(d.requestDate); setNeededBy(d.neededBy ?? ''); setNotes(d.notes ?? '')
    setLines(d.lines.map((l) => ({ key: nextKey++, productId: l.productId, productCatalogItemId: l.productCatalogItemId, itemName: l.itemName,
      itemCode: l.itemCode, quantity: l.quantity, unit: l.unit, description: l.description, stock: l.stock })))
  }, [d])

  const editable = !requestId || d?.status === 'Draft'
  const setLine = (key: number, patch: Partial<Line>) => setLines((ls) => ls.map((l) => (l.key === key ? { ...l, ...patch } : l)))
  // Adding an item already on the request adds one more instead of a second line
  const addItem = (i: FoundItem) => setLines((ls) => {
    const same = ls.find((l) => (i.kind === 'product' ? l.productId === i.id : l.productCatalogItemId === i.id))
    if (same) return ls.map((l) => (l === same ? { ...l, quantity: l.quantity + 1 } : l))
    return [...ls, { key: nextKey++, productId: i.kind === 'product' ? i.id : null, productCatalogItemId: i.kind === 'listed' ? i.id : null,
      itemName: i.name, itemCode: i.code, quantity: 1, unit: i.unit ?? 'pcs', description: null, stock: i.stock }]
  })
  const addTyped = (name: string) => setLines((ls) => [...ls, { key: nextKey++, productId: null, productCatalogItemId: null, itemName: name,
    itemCode: null, quantity: 1, unit: 'pcs', description: null, stock: null }])
  const added = new Map(lines.flatMap((l) => (l.productId ? [[itemKey({ kind: 'product', id: l.productId }), l.quantity] as const]
    : l.productCatalogItemId ? [[itemKey({ kind: 'listed', id: l.productCatalogItemId }), l.quantity] as const] : [])))
  const refresh = (saved: PurchaseRequestDetail) => {
    queryClient.setQueryData(['purchaseRequest', saved.id], saved)
    queryClient.invalidateQueries({ queryKey: ['purchaseRequests'] })
  }

  const save = useMutation({
    mutationFn: () => purchaseRequestsApi.save(requestId, {
      supplierId: supplierId ?? 0, requestDate: requestDate || null, neededBy: neededBy || null, notes: notes.trim() || null,
      lines: lines.filter((l) => l.productId || l.productCatalogItemId || l.itemName?.trim())
        .map(({ productId, productCatalogItemId, itemName, quantity, unit, description }) => ({ productId, productCatalogItemId, itemName, quantity, unit, description })),
    }),
    onSuccess: (saved) => { setError(null); refresh(saved); if (!requestId) navigate(`/purchasing/requests/${saved.id}`, { replace: true }) },
    onError: (e) => setError(errorMessage(e)),
  })
  const markSent = useMutation({ mutationFn: () => purchaseRequestsApi.markSent(requestId!), onSuccess: refresh, onError: (e) => setError(errorMessage(e)) })
  const cancel = useMutation({ mutationFn: () => purchaseRequestsApi.cancel(requestId!), onSuccess: refresh, onError: (e) => setError(errorMessage(e)) })
  const remove = useConfirmDelete<PurchaseRequestDetail>({ what: 'draft request', name: (r) => `${r.requestNo} — ${r.supplierName}`,
    remove: (r) => purchaseRequestsApi.remove(r.id), invalidate: ['purchaseRequests'], onDeleted: () => navigate('/purchasing/requests') })

  if (requestId && existing.isLoading) return <PageLoading />
  if (existing.error) return <ErrorNotice error={existing.error} />

  const supplier = suppliers.data?.find((s) => s.id === supplierId)
  const filled = lines.filter((l) => l.productId || l.productCatalogItemId || l.itemName?.trim())
  const fileName = `${d?.requestNo ?? 'purchase-request'}.pdf`
  const message = d ? `Hello ${d.supplierName}, please find our purchase request ${d.requestNo} (${d.lines.length} item${d.lines.length === 1 ? '' : 's'}) from ${settings.data?.shop.name ?? 'us'}. Kindly confirm availability, price and delivery. Thank you.` : ''

  // Share the PDF itself where the device allows it (phones, Safari); otherwise download it to attach
  const sharePdf = async () => {
    if (!d) return
    try {
      const blob = await fetchBlob(purchaseRequestsApi.pdfPath(d.id))
      const file = new File([blob], fileName, { type: 'application/pdf' })
      if (navigator.canShare?.({ files: [file] })) {
        await navigator.share({ files: [file], title: `Purchase request ${d.requestNo}`, text: message })
        setShareNote('Shared. Mark the request as sent once the supplier has it.')
      } else {
        await download(purchaseRequestsApi.pdfPath(d.id), fileName)
        setShareNote(`This browser can't share files directly, so ${fileName} was downloaded. Attach it in WhatsApp or email.`)
      }
    } catch (e) {
      if ((e as Error).name !== 'AbortError') setError(errorMessage(e))
    }
  }
  const viaApp = async (link: string) => {
    if (!d) return
    await download(purchaseRequestsApi.pdfPath(d.id), fileName)
    window.open(link, '_blank', 'noopener')
    setShareNote(`${fileName} was downloaded — attach it to the message.`)
  }

  return (
    <>
      <PageHeader title={d ? <>{d.requestNo} <StatusTag status={d.status} size="md" /></> : 'New purchase request'}
        crumbs={[{ label: 'Purchase requests', to: '/purchasing/requests' }]}
        description={d ? `${d.supplierName} · ${formatDate(d.requestDate)}${d.createdBy ? ` · by ${d.createdBy}` : ''}${d.sentAt ? ` · sent ${formatDateTime(d.sentAt)}` : ''}`
          : 'Choose the supplier, then add the items and quantities you need.'} />

      <Stack gap={6}>
        {error && <InlineNotification kind="error" title="Not saved" subtitle={error} lowContrast onClose={() => setError(null)} />}

        {d && (
          <Tile className="request-share">
            <div>
              <h3 className="request-share__title">{d.status === 'Cancelled' ? 'Cancelled request' : `Send to ${d.supplierName}`}</h3>
              <p className="cell-sub">{d.status === 'Cancelled' ? 'The PDF is stamped CANCELLED.' : 'The PDF carries your logo and lists the items and quantities — no prices.'}</p>
            </div>
            <div className="button-row">
              <Button kind="tertiary" renderIcon={DocumentPdf} onClick={() => openPdf(purchaseRequestsApi.pdfPath(d.id))}>View PDF</Button>
              <Button kind="tertiary" renderIcon={DocumentDownload} onClick={() => download(purchaseRequestsApi.pdfPath(d.id), fileName)}>Download</Button>
              {d.status !== 'Cancelled' && <Button kind="tertiary" renderIcon={Share} onClick={sharePdf}>Share PDF</Button>}
              {d.status !== 'Cancelled' && d.supplierPhone && <Button kind="tertiary" onClick={() => viaApp(whatsAppLink(d.supplierPhone!, message))}>WhatsApp</Button>}
              {d.status !== 'Cancelled' && d.supplierEmail && <Button kind="tertiary" renderIcon={Email}
                onClick={() => viaApp(`mailto:${d.supplierEmail}?subject=${encodeURIComponent(`Purchase request ${d.requestNo}`)}&body=${encodeURIComponent(message)}`)}>Email</Button>}
              {d.status === 'Draft' && <Button renderIcon={Send} disabled={markSent.isPending} onClick={() => markSent.mutate()}>Mark as sent</Button>}
            </div>
            {shareNote && <InlineNotification kind="info" title={shareNote} lowContrast onClose={() => setShareNote(null)} />}
          </Tile>
        )}

        <Tile>
          <Grid narrow>
            <Column sm={4} md={4} lg={8}>
              <ComboBox id="pr-supplier" titleText="Supplier *" placeholder="Choose the supplier" items={suppliers.data ?? []} readOnly={!editable}
                itemToString={(s) => s?.name ?? ''} selectedItem={supplier ?? null} onChange={({ selectedItem }) => setSupplierId(selectedItem?.id ?? null)}
                helperText={supplier ? [supplier.contactPerson, supplier.phone, supplier.email].filter(Boolean).join(' · ') : undefined} />
            </Column>
            <Column sm={4} md={2} lg={4} >
              <TextInput id="pr-date" type="date" labelText="Request date" value={requestDate} readOnly={!editable} onChange={(e) => setRequestDate(e.target.value)} />
            </Column>
            <Column sm={4} md={2} lg={4} >
              <TextInput id="pr-needed" type="date" labelText="Needed by (optional)" value={neededBy} readOnly={!editable} min={requestDate} onChange={(e) => setNeededBy(e.target.value)} />
            </Column>
          </Grid>
        </Tile>

        {editable && (
          <Tile className="item-finder-tile">
            <h3 className="request-share__title">Add items</h3>
            <ItemFinder added={added} onAdd={addItem} onAddTyped={addTyped} />
          </Tile>
        )}

        <h3 className="request-share__title">Items on this request{lines.length > 0 && ` (${lines.length})`}</h3>
        {lines.length === 0 ? <p className="request-empty">No items yet — find them above and press Add.</p> : (
        <div className="request-lines-wrap">
        <Table size="sm" className="invoice-lines request-lines">
          <TableHead>
            <TableRow>
              <TableHeader>#</TableHeader>
              <TableHeader>Item *</TableHeader>
              <TableHeader className="cell-end">Quantity *</TableHeader>
              <TableHeader>Unit</TableHeader>
              <TableHeader>Description / notes</TableHeader>
              {editable && <TableHeader />}
            </TableRow>
          </TableHead>
          <TableBody>
            {lines.map((l, n) => {
              return (
                <TableRow key={l.key}>
                  <TableCell className="cell-sub">{n + 1}</TableCell>
                  <TableCell className="line-product">
                    <div className="request-item">
                      <strong>{l.itemName}</strong>
                      <div className="cell-sub">
                        {l.itemCode && <span>{l.itemCode} </span>}
                        {l.productId ? (l.stock != null && <span>· {formatNumber(l.stock)} in stock</span>)
                          : l.productCatalogItemId ? <Tag size="sm" type="purple">Not stocked yet</Tag> : <Tag size="sm" type="cool-gray">Typed item</Tag>}
                      </div>
                    </div>
                  </TableCell>
                  <TableCell className="cell-end">
                    <NumberInput id={`pr-q-${l.key}`} label="" hideLabel size="sm" hideSteppers min={0} value={l.quantity} readOnly={!editable}
                      onChange={(_e, { value }) => setLine(l.key, { quantity: Number(value) || 0 })} />
                  </TableCell>
                  <TableCell>
                    <TextInput id={`pr-u-${l.key}`} labelText="" hideLabel size="sm" placeholder={editable ? 'pcs, L, drum' : ''} value={l.unit ?? ''} readOnly={!editable}
                      onChange={(e) => setLine(l.key, { unit: e.target.value || null })} />
                  </TableCell>
                  <TableCell>
                    <TextInput id={`pr-d-${l.key}`} labelText="" hideLabel size="sm" placeholder={editable ? 'e.g. same brand as last time, urgent' : ''} value={l.description ?? ''} readOnly={!editable}
                      onChange={(e) => setLine(l.key, { description: e.target.value || null })} />
                  </TableCell>
                  {editable && (
                    <TableCell>
                      <Button kind="ghost" size="sm" hasIconOnly renderIcon={TrashCan} iconDescription="Remove line"
                        onClick={() => setLines((ls) => ls.filter((x) => x.key !== l.key))} />
                    </TableCell>
                  )}
                </TableRow>
              )
            })}
          </TableBody>
        </Table>
        </div>
        )}

        <TextArea id="pr-notes" labelText="Notes for the supplier" rows={3} readOnly={!editable} placeholder={editable ? 'e.g. deliver to the shop before noon, call before dispatch' : ''}
          value={notes} onChange={(e) => setNotes(e.target.value)} />

        <ButtonSet className="request-actions">
          {editable && (
            <Button disabled={!supplierId || filled.length === 0 || save.isPending} onClick={() => save.mutate()}>
              {save.isPending ? 'Saving…' : requestId ? 'Save changes' : 'Save request'}
            </Button>
          )}
          {d?.status === 'Draft' && <Button kind="danger--tertiary" renderIcon={TrashCan} onClick={() => remove.ask(d)}>Delete draft</Button>}
          {d?.status === 'Sent' && <Button kind="danger--tertiary" renderIcon={Close} disabled={cancel.isPending} onClick={() => cancel.mutate()}>Cancel request</Button>}
        </ButtonSet>
        {!editable && d?.status !== 'Cancelled' && <p className="form-hint">This request was sent, so it can't be changed. Cancel it and create a new one if the items change.</p>}
      </Stack>
      {remove.modal}
    </>
  )
}
