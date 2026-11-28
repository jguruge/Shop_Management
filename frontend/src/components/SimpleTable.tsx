import type { ReactNode } from 'react'
import {
  Pagination, Table, TableBody, TableCell, TableContainer, TableHead, TableHeader, TableRow, TableToolbar,
  TableToolbarContent, TableToolbarSearch,
} from '@carbon/react'
import { Empty, TableLoading } from './States'

export interface Column<T> {
  key: string
  header: ReactNode
  render: (row: T) => ReactNode
  align?: 'start' | 'end'
  width?: string
}

interface Props<T> {
  title?: ReactNode
  description?: ReactNode
  columns: Column<T>[]
  rows: T[] | undefined
  rowKey: (row: T) => string | number
  loading?: boolean
  onRowClick?: (row: T) => void
  emptyText?: string
  search?: { value: string; onChange: (value: string) => void; placeholder?: string }
  toolbar?: ReactNode
  footer?: ReactNode
  size?: 'xs' | 'sm' | 'md' | 'lg'
  rowClassName?: (row: T) => string | undefined
}

export function SimpleTable<T>({ title, description, columns, rows, rowKey, loading, onRowClick, emptyText = 'Nothing here yet.', search, toolbar, footer, size = 'md', rowClassName }: Props<T>) {
  return (
    <TableContainer title={title} description={description} className="simple-table">
      {(search || toolbar) && (
        <TableToolbar>
          <TableToolbarContent>
            {search && (
              <TableToolbarSearch persistent placeholder={search.placeholder ?? 'Search'} value={search.value}
                onChange={(e) => search.onChange(typeof e === 'string' ? e : (e.target as HTMLInputElement).value)} />
            )}
            {toolbar}
          </TableToolbarContent>
        </TableToolbar>
      )}
      {loading ? <TableLoading columns={columns.length} /> : (
        <Table size={size} useZebraStyles={false}>
          <TableHead>
            <TableRow>
              {columns.map((c) => (
                <TableHeader key={c.key} className={c.align === 'end' ? 'cell-end' : undefined} style={c.width ? { width: c.width } : undefined}>
                  {c.header}
                </TableHeader>
              ))}
            </TableRow>
          </TableHead>
          <TableBody>
            {rows?.map((row) => (
              <TableRow key={rowKey(row)} onClick={onRowClick ? () => onRowClick(row) : undefined}
                className={[onRowClick ? 'row-clickable' : '', rowClassName?.(row) ?? ''].join(' ')}>
                {columns.map((c) => (
                  <TableCell key={c.key} className={c.align === 'end' ? 'cell-end' : undefined}>{c.render(row)}</TableCell>
                ))}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
      {!loading && rows?.length === 0 && <Empty title={emptyText} />}
      {footer}
    </TableContainer>
  )
}

export function Pager({ page, pageSize, total, onChange }: { page: number; pageSize: number; total: number; onChange: (page: number, pageSize: number) => void }) {
  return (
    <Pagination page={page} pageSize={pageSize} pageSizes={[25, 50, 100]} totalItems={total}
      onChange={({ page: p, pageSize: s }: { page: number; pageSize: number }) => onChange(p, s)} />
  )
}
