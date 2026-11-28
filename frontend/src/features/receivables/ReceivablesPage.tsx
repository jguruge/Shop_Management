import { useState } from 'react'
import { Checkbox, Select, SelectItem, Tab, TabList, TabPanel, TabPanels, Tabs } from '@carbon/react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { PageHeader } from '../../components/PageHeader'
import { Pager, SimpleTable } from '../../components/SimpleTable'
import { StatusTag } from '../../components/StatusTag'
import { useDebounced } from '../../components/useDebounced'
import { formatAmount, formatDate, whatsAppLink } from '../../lib/format'
import { customerTypeLabel } from '../customers/api'
import { receivablesApi } from './api'

export default function ReceivablesPage() {
  const navigate = useNavigate()
  const { isManager } = useAuth()
  const [overdueOnly, setOverdueOnly] = useState(false)
  const [mine, setMine] = useState(!isManager)
  const [status, setStatus] = useState('Open')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const debounced = useDebounced(search)

  const collection = useQuery({ queryKey: ['collection', overdueOnly, mine], queryFn: () => receivablesApi.collectionList(overdueOnly, mine) })
  const credits = useQuery({ queryKey: ['credits', 'list', status, debounced, page], queryFn: () => receivablesApi.credits({ status, search: debounced, page, pageSize: 25 }) })
  const aging = useQuery({ queryKey: ['aging', mine], queryFn: () => receivablesApi.aging(mine) })

  return (
    <>
      <PageHeader title="Receivables & collections" description="Goods given on credit, who owes what, and who to call" />
      <Tabs>
        <TabList aria-label="Receivables">
          <Tab>Collection list</Tab><Tab>Credit sales</Tab><Tab>Aging</Tab>
        </TabList>
        <TabPanels>
          <TabPanel>
            <div className="filter-bar">
              <Checkbox id="od" labelText="Overdue only" checked={overdueOnly} onChange={(_e, { checked }) => setOverdueOnly(checked)} />
              <Checkbox id="mine" labelText="My customers only" checked={mine} onChange={(_e, { checked }) => setMine(checked)} />
            </div>
            <SimpleTable rows={collection.data} loading={collection.isLoading} rowKey={(c) => c.customerId} onRowClick={(c) => navigate(`/customers/${c.customerId}`)}
              emptyText="Nobody owes money. 🎉"
              columns={[
                { key: 'n', header: 'Customer', render: (c) => <><strong>{c.name}</strong><div className="cell-sub">{customerTypeLabel[c.type]} · {c.unpaidInvoices} unpaid bills</div></> },
                { key: 'm', header: 'Phone', render: (c) => <span onClick={(e) => e.stopPropagation()}><a href={`tel:${c.mobile}`}>{c.mobile}</a> · <a href={whatsAppLink(c.mobile, '')} target="_blank" rel="noreferrer">WhatsApp</a></span> },
                { key: 'o', header: 'Outstanding', align: 'end', render: (c) => formatAmount(c.outstanding) },
                { key: 'od', header: 'Overdue', align: 'end', render: (c) => (c.overdue ? <span className="text-negative">{formatAmount(c.overdue)}</span> : '—') },
                { key: 'days', header: 'Days overdue', align: 'end', render: (c) => c.daysOverdue || '—' },
                { key: 'old', header: 'Oldest unpaid', render: (c) => formatDate(c.oldestUnpaidDate) },
                { key: 'lp', header: 'Last payment', render: (c) => formatDate(c.lastPaymentDate) },
                { key: 'pr', header: 'Promise / note', render: (c) => <span className="cell-sub">{c.promiseDate && `Promised ${formatDate(c.promiseDate)}. `}{c.lastNote}</span> },
              ]} />
          </TabPanel>
          <TabPanel>
            <div className="filter-bar">
              <Select id="st" labelText="Status" value={status} onChange={(e) => { setStatus(e.target.value); setPage(1) }}>
                <SelectItem value="Open" text="Unpaid (all)" /><SelectItem value="Overdue" text="Overdue" /><SelectItem value="PartiallyPaid" text="Partially paid" />
                <SelectItem value="Paid" text="Paid" /><SelectItem value="WrittenOff" text="Written off" /><SelectItem value="" text="All" />
              </Select>
            </div>
            <SimpleTable rows={credits.data?.items} loading={credits.isLoading} rowKey={(c) => c.id} onRowClick={(c) => navigate(`/customers/${c.customerId}`)}
              search={{ value: search, onChange: setSearch, placeholder: 'Customer, mobile or sale no.' }}
              columns={[
                { key: 'no', header: 'Sale', render: (c) => c.saleNo },
                { key: 'd', header: 'Date', render: (c) => formatDate(c.saleDate) },
                { key: 'c', header: 'Customer', render: (c) => <>{c.customerName}<div className="cell-sub">{c.items}</div></> },
                { key: 's', header: 'Seller', render: (c) => c.seller },
                { key: 'cr', header: 'Credit', align: 'end', render: (c) => formatAmount(c.creditAmount) },
                { key: 'b', header: 'Balance', align: 'end', render: (c) => formatAmount(c.balance) },
                { key: 'due', header: 'Due', render: (c) => <>{formatDate(c.dueDate)}{c.daysOverdue > 0 && <div className="cell-sub text-negative">{c.daysOverdue} days</div>}</> },
                { key: 'st', header: 'Status', render: (c) => <StatusTag status={c.status} /> },
              ]}
              footer={credits.data && <Pager page={page} pageSize={25} total={credits.data.total} onChange={(p) => setPage(p)} />} />
          </TabPanel>
          <TabPanel>
            <SimpleTable rows={aging.data ? [...aging.data.rows, aging.data.totals] : undefined} loading={aging.isLoading} rowKey={(r) => r.customerId + r.name}
              onRowClick={(r) => r.customerId && navigate(`/customers/${r.customerId}`)} rowClassName={(r) => (r.customerId === 0 ? 'row-total' : undefined)}
              columns={[
                { key: 'n', header: 'Customer', render: (r) => r.name },
                { key: 'c', header: 'Not due', align: 'end', render: (r) => formatAmount(r.current) },
                { key: 'a', header: '1–7', align: 'end', render: (r) => formatAmount(r.days1To7) },
                { key: 'b', header: '8–30', align: 'end', render: (r) => formatAmount(r.days8To30) },
                { key: 'd', header: '31–60', align: 'end', render: (r) => formatAmount(r.days31To60) },
                { key: 'e', header: '61–90', align: 'end', render: (r) => formatAmount(r.days61To90) },
                { key: 'f', header: '90+', align: 'end', render: (r) => formatAmount(r.over90) },
                { key: 't', header: 'Total', align: 'end', render: (r) => <strong>{formatAmount(r.total)}</strong> },
              ]} />
          </TabPanel>
        </TabPanels>
      </Tabs>
    </>
  )
}
