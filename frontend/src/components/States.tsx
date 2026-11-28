import { DataTableSkeleton, InlineNotification, Loading } from '@carbon/react'
import { errorMessage } from '../lib/api'

export function ErrorNotice({ error, title = 'Could not load data' }: { error: unknown; title?: string }) {
  return <InlineNotification kind="error" title={title} subtitle={errorMessage(error)} hideCloseButton lowContrast />
}

export function TableLoading({ columns = 5 }: { columns?: number }) {
  return <DataTableSkeleton columnCount={columns} rowCount={6} showHeader={false} showToolbar={false} />
}

export function PageLoading() {
  return <Loading withOverlay={false} description="Loading" />
}

export function Empty({ title, children }: { title: string; children?: React.ReactNode }) {
  return (
    <div className="empty-state">
      <h3>{title}</h3>
      {children && <div className="empty-state__body">{children}</div>}
    </div>
  )
}
