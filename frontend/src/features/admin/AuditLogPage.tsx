import { useState } from 'react'
import { CodeSnippet } from '@carbon/react'
import { useQuery } from '@tanstack/react-query'
import { PageHeader } from '../../components/PageHeader'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { useDebounced } from '../../components/useDebounced'
import { formatDateTime } from '../../lib/format'
import { adminApi } from './api'

export default function AuditLogPage() {
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [open, setOpen] = useState<number | null>(null)
  const debounced = useDebounced(search)
  const audit = useQuery({ queryKey: ['audit', debounced, page], queryFn: () => adminApi.audit({ search: debounced, page, pageSize: 50 }) })
  return (
    <>
      <PageHeader title="Audit log" description="Who changed what, and when (read-only)" />
      <SimpleTable size="sm" rows={audit.data?.items} loading={audit.isLoading} rowKey={(a) => a.id} onRowClick={(a) => setOpen(open === a.id ? null : a.id)}
        search={{ value: search, onChange: setSearch, placeholder: 'Record type or user' }}
        columns={[
          { key: 't', header: 'Time', render: (a) => formatDateTime(a.occurredAt) },
          { key: 'u', header: 'User', render: (a) => a.username ?? 'System' },
          { key: 'a', header: 'Action', render: (a) => a.action },
          { key: 'e', header: 'Record', render: (a) => `${a.entityType} #${a.entityId ?? ''}` },
          { key: 'c', header: 'Changes', render: (a) => open === a.id
            ? <CodeSnippet type="multi" feedback="Copied">{JSON.stringify(JSON.parse(a.changesJson ?? '{}'), null, 2)}</CodeSnippet>
            : <span className="cell-sub">{Object.keys(JSON.parse(a.changesJson ?? '{}')).slice(0, 5).join(', ')} — click to expand</span> },
        ]}
        footer={audit.data && <Pager page={page} pageSize={50} total={audit.data.total} onChange={(p) => setPage(p)} />} />
    </>
  )
}
