import { useEffect, useState } from 'react'
import {
  Button, Dropdown, FileUploaderDropContainer, FileUploaderItem, InlineLoading, InlineNotification, Modal, Select, SelectItem, Stack, Tag, TextArea, TextInput,
} from '@carbon/react'
import { Add, Document as DocIcon, DocumentDownload, DocumentPdf, Folders, Image, Upload, View } from '@carbon/icons-react'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useAuth } from '../../auth/context'
import { PageHeader } from '../../components/PageHeader'
import { RowActions } from '../../components/RowActions'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { useConfirmDelete } from '../../components/useConfirmDelete'
import { useDebounced } from '../../components/useDebounced'
import { download, errorMessage, fetchBlob } from '../../lib/api'
import { formatDateTime } from '../../lib/format'
import { documentsApi, formatSize, type DocumentCategory, type DocumentKind, type ShopDocument } from './api'
import { CategoryField } from './CategoryField'

const MAX = 25 * 1024 * 1024
const kindIcon = { Pdf: DocumentPdf, Image, Other: DocIcon }
const withoutExtension = (name: string) => name.replace(/\.[^.]+$/, '')

// Documents section: keep any file with a name, find it again, view or download it
export default function DocumentsPage() {
  const { isManager } = useAuth()
  const queryClient = useQueryClient()
  const [search, setSearch] = useState('')
  const [kind, setKind] = useState<DocumentKind | ''>('')
  const [categoryId, setCategoryId] = useState(0)
  const [managing, setManaging] = useState(false)
  const [page, setPage] = useState(1)
  const debounced = useDebounced(search.trim())
  const q = { search: debounced || undefined, kind: kind || undefined, categoryId: categoryId || undefined, page, pageSize: 25 }
  const categories = useQuery({ queryKey: ['documentCategories'], queryFn: documentsApi.categories })
  const categoryItems = [{ id: 0, name: 'All categories', displayOrder: 0, documentCount: 0 }, ...(categories.data ?? [])]
  const docs = useQuery({ queryKey: ['documents', q], queryFn: () => documentsApi.list(q), placeholderData: keepPreviousData })

  const [adding, setAdding] = useState(false)
  const [editing, setEditing] = useState<ShopDocument | null>(null)
  const [viewing, setViewing] = useState<ShopDocument | null>(null)
  const remove = useConfirmDelete<ShopDocument>({ what: 'document', name: (d) => d.name, remove: (d) => documentsApi.remove(d.id), invalidate: ['documents'] })
  const open = (d: ShopDocument) => (d.canPreview ? setViewing(d) : void download(documentsApi.filePath(d.id), d.fileName, { download: true }))

  return (
    <>
      <PageHeader title="Documents" description="Keep licences, agreements, warranty cards, price lists and photos in one place, and open them any time."
        actions={isManager && <>
          <Button kind="tertiary" renderIcon={Folders} onClick={() => setManaging(true)}>Categories</Button>
          <Button renderIcon={Upload} onClick={() => setAdding(true)}>Add document</Button>
        </>} />
      <div className="filter-bar">
        <Dropdown id="doc-category" titleText="Category" label="All categories" items={categoryItems}
          itemToString={(c) => (c ? (c.id ? `${c.name} (${c.documentCount})` : c.name) : '')}
          selectedItem={categoryItems.find((c) => c.id === categoryId) ?? categoryItems[0]} onChange={({ selectedItem }) => { setCategoryId(selectedItem?.id ?? 0); setPage(1) }} />
        <Select id="doc-kind" labelText="Type" value={kind} onChange={(e) => { setKind(e.target.value as DocumentKind | ''); setPage(1) }}>
          <SelectItem value="" text="All files" /><SelectItem value="Pdf" text="PDF" /><SelectItem value="Image" text="Images" /><SelectItem value="Other" text="Other files" />
        </Select>
      </div>
      <SimpleTable rows={docs.data?.items} loading={docs.isLoading} rowKey={(d) => d.id} onRowClick={open}
        search={{ value: search, onChange: (v) => { setSearch(v); setPage(1) }, placeholder: 'Search document name, file name or note' }}
        emptyText={debounced || kind || categoryId ? 'No document matches.' : isManager ? 'No documents yet — press Add document to upload one.' : 'No documents yet.'}
        columns={[
          { key: 'n', header: 'Document', render: (d) => {
            const Icon = kindIcon[d.kind]
            return (
              <div className="doc-name">
                <Icon size={24} className={`doc-name__icon doc-name__icon--${d.kind.toLowerCase()}`} />
                <div><strong>{d.name}</strong>{d.notes && <div className="cell-sub">{d.notes}</div>}</div>
              </div>
            )
          } },
          { key: 'c', header: 'Category', render: (d) => (d.categoryName ? <Tag size="sm" type="blue">{d.categoryName}</Tag> : <span className="cell-sub">—</span>) },
          { key: 'f', header: 'File', render: (d) => <>{d.fileName}<div className="cell-sub">{formatSize(d.sizeBytes)}</div></> },
          { key: 'u', header: 'Added', render: (d) => <>{formatDateTime(d.createdAt)}{d.uploadedBy && <div className="cell-sub">by {d.uploadedBy}</div>}</> },
          { key: 'a', header: '', width: isManager ? '14rem' : '9rem', render: (d) => (
            <div className="doc-actions" onClick={(e) => e.stopPropagation()}>
              <Button kind="ghost" size="sm" renderIcon={d.canPreview ? View : DocumentDownload} onClick={() => open(d)}>{d.canPreview ? 'View' : 'Download'}</Button>
              {isManager && <RowActions name={d.name} onEdit={() => setEditing(d)} onDelete={() => remove.ask(d)} />}
            </div>
          ) },
        ]}
        footer={docs.data && docs.data.total > 25 && <Pager page={page} pageSize={25} total={docs.data.total} onChange={(p) => setPage(p)} />} />
      {remove.modal}

      {adding && <AddDocument onClose={() => setAdding(false)} onSaved={() => { setAdding(false); queryClient.invalidateQueries({ queryKey: ['documents'] }) }} />}
      {editing && <EditDocument doc={editing} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); queryClient.invalidateQueries({ queryKey: ['documents'] }) }} />}
      {viewing && <Viewer doc={viewing} onClose={() => setViewing(null)} />}
      {managing && <ManageCategories onClose={() => setManaging(false)} />}
    </>
  )
}

function AddDocument({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const [name, setName] = useState('')
  const [notes, setNotes] = useState('')
  const [categoryId, setCategoryId] = useState<number | null>(null)
  const [file, setFile] = useState<File | null>(null)
  const [fileError, setFileError] = useState<string | null>(null)
  const save = useMutation({ mutationFn: () => documentsApi.upload(name.trim(), notes.trim(), categoryId!, file!), onSuccess: onSaved })
  const choose = (f: File | undefined) => {
    if (!f) return
    if (f.size > MAX) { setFileError(`${f.name} is ${formatSize(f.size)} — the limit is 25 MB.`); return }
    setFileError(null)
    setFile(f)
    if (!name.trim()) setName(withoutExtension(f.name))
  }
  return (
    <Modal open modalHeading="Add document" primaryButtonText={save.isPending ? 'Uploading…' : 'Upload'} secondaryButtonText="Cancel"
      primaryButtonDisabled={!file || !name.trim() || !categoryId || save.isPending} onRequestClose={onClose} onRequestSubmit={() => save.mutate()}>
      <Stack gap={5}>
        {save.error && <InlineNotification kind="error" title="Not uploaded" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
        <TextInput id="doc-name" labelText="Document name *" placeholder="e.g. Business registration 2026" value={name} maxLength={150}
          onChange={(e) => setName(e.target.value)} />
        <CategoryField id="doc-cat" value={categoryId} onChange={setCategoryId} />
        <TextArea id="doc-notes" labelText="Note (optional)" rows={2} placeholder="e.g. renew before 31 March" value={notes} maxLength={1000}
          onChange={(e) => setNotes(e.target.value)} />
        <div>
          <p className="cds--label">File *</p>
          {file ? (
            <FileUploaderItem name={`${file.name} · ${formatSize(file.size)}`} status="edit" iconDescription="Remove file" onDelete={() => setFile(null)} />
          ) : (
            <FileUploaderDropContainer labelText="Drag a file here, or click to choose — PDF, photo, Word, Excel or any other file (up to 25 MB)"
              onAddFiles={(_e: unknown, { addedFiles }: { addedFiles: File[] }) => choose(addedFiles[0])} />
          )}
          {fileError && <p className="doc-error">{fileError}</p>}
        </div>
      </Stack>
    </Modal>
  )
}

function EditDocument({ doc, onClose, onSaved }: { doc: ShopDocument; onClose: () => void; onSaved: () => void }) {
  const [name, setName] = useState(doc.name)
  const [notes, setNotes] = useState(doc.notes ?? '')
  const [categoryId, setCategoryId] = useState<number | null>(doc.categoryId)
  const save = useMutation({ mutationFn: () => documentsApi.update(doc.id, { name: name.trim(), notes: notes.trim() || null, categoryId: categoryId! }), onSuccess: onSaved })
  return (
    <Modal open modalHeading="Edit document" primaryButtonText="Save" secondaryButtonText="Cancel" primaryButtonDisabled={!name.trim() || !categoryId || save.isPending}
      onRequestClose={onClose} onRequestSubmit={() => save.mutate()}>
      <Stack gap={5}>
        {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
        <TextInput id="doc-edit-name" labelText="Document name *" value={name} maxLength={150} onChange={(e) => setName(e.target.value)} />
        <CategoryField id="doc-edit-cat" value={categoryId} onChange={setCategoryId} />
        <TextArea id="doc-edit-notes" labelText="Note" rows={2} value={notes} maxLength={1000} onChange={(e) => setNotes(e.target.value)} />
        <p className="cell-sub">File: {doc.fileName} · {formatSize(doc.sizeBytes)} — to replace the file, delete this document and add it again.</p>
      </Stack>
    </Modal>
  )
}

// Shows a PDF, image or text file inside the app (only types the server marks as safe to preview)
function Viewer({ doc, onClose }: { doc: ShopDocument; onClose: () => void }) {
  const [url, setUrl] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  useEffect(() => {
    let objectUrl: string | null = null
    fetchBlob(documentsApi.filePath(doc.id))
      .then((blob) => { objectUrl = URL.createObjectURL(blob); setUrl(objectUrl) })
      .catch((e) => setError(errorMessage(e)))
    return () => { if (objectUrl) URL.revokeObjectURL(objectUrl) }
  }, [doc.id])
  return (
    <Modal open passiveModal size="lg" modalHeading={doc.name} modalLabel={`${doc.fileName} · ${formatSize(doc.sizeBytes)}`} onRequestClose={onClose}
      className="doc-viewer">
      <div className="doc-viewer__actions">
        <Button kind="tertiary" size="sm" renderIcon={DocumentDownload} onClick={() => download(documentsApi.filePath(doc.id), doc.fileName, { download: true })}>Download</Button>
        {url && <Button kind="ghost" size="sm" href={url} target="_blank" rel="noopener">Open in new tab</Button>}
      </div>
      {doc.notes && <p className="cell-sub">{doc.notes}</p>}
      <div className="doc-viewer__frame">
        {error ? <InlineNotification kind="error" title="Could not open the file" subtitle={error} lowContrast hideCloseButton />
          : !url ? <InlineLoading description="Opening…" />
          : doc.kind === 'Image' ? <img src={url} alt={doc.name} />
          : <iframe src={url} title={doc.name} />}
      </div>
    </Modal>
  )
}

// Add, rename or remove categories; a category that still has documents can't be removed
function ManageCategories({ onClose }: { onClose: () => void }) {
  const queryClient = useQueryClient()
  const categories = useQuery({ queryKey: ['documentCategories'], queryFn: documentsApi.categories })
  const [editing, setEditing] = useState<{ id: number | null; name: string } | null>(null)
  const refresh = () => { queryClient.invalidateQueries({ queryKey: ['documentCategories'] }); queryClient.invalidateQueries({ queryKey: ['documents'] }) }
  const save = useMutation({ mutationFn: () => documentsApi.saveCategory(editing!.id, { name: editing!.name.trim(),
    displayOrder: categories.data?.find((c) => c.id === editing!.id)?.displayOrder }), onSuccess: () => { setEditing(null); refresh() } })
  const remove = useConfirmDelete<DocumentCategory>({ what: 'category', name: (c) => c.name, remove: (c) => documentsApi.removeCategory(c.id),
    invalidate: ['documentCategories', 'documents'], note: 'Only an empty category can be deleted — move its documents to another category first.' })
  return (
    <Modal open passiveModal modalHeading="Document categories" onRequestClose={onClose}>
      <Stack gap={5}>
        {save.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(save.error)} lowContrast hideCloseButton />}
        {editing ? (
          <div className="doc-category__new">
            <TextInput id="cat-name" labelText={editing.id ? 'Rename category' : 'New category'} value={editing.name} maxLength={80} autoFocus
              onChange={(e) => setEditing({ ...editing, name: e.target.value })} onKeyDown={(e) => { if (e.key === 'Enter' && editing.name.trim()) save.mutate() }} />
            <Button size="md" disabled={!editing.name.trim() || save.isPending} onClick={() => save.mutate()}>Save</Button>
            <Button size="md" kind="ghost" onClick={() => { setEditing(null); save.reset() }}>Cancel</Button>
          </div>
        ) : <div><Button kind="tertiary" size="sm" renderIcon={Add} onClick={() => setEditing({ id: null, name: '' })}>Add category</Button></div>}
        <SimpleTable size="sm" rows={categories.data} loading={categories.isLoading} rowKey={(c) => c.id}
          columns={[
            { key: 'n', header: 'Category', render: (c) => <strong>{c.name}</strong> },
            { key: 'd', header: 'Documents', align: 'end', render: (c) => c.documentCount },
            { key: 'x', header: '', width: '7rem', render: (c) => <RowActions name={c.name} onEdit={() => setEditing({ id: c.id, name: c.name })} onDelete={() => remove.ask(c)} /> },
          ]} />
        {remove.modal}
      </Stack>
    </Modal>
  )
}
