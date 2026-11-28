import { useMemo, useState } from 'react'
import { ClickableTile, ContentSwitcher, Search, Switch, Tag } from '@carbon/react'
import { ArrowRight } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { PageHeader } from '../../components/PageHeader'
import { Empty, PageLoading } from '../../components/States'
import { reportsApi, type ReportFilter } from './api'

const filterNames: Partial<Record<ReportFilter, string>> = {
  from: 'Period', seller: 'Seller', customer: 'Customer', product: 'Product', category: 'Category', supplier: 'Supplier',
  days: 'Days', alert: 'Week', saleStatus: 'Status', method: 'Payment method', expenseType: 'Expense type', movementType: 'Movement', stockStatus: 'Stock level',
}

export default function ReportsPage() {
  const navigate = useNavigate()
  const reports = useQuery({ queryKey: ['reports'], queryFn: reportsApi.list })
  const [search, setSearch] = useState('')
  const [group, setGroup] = useState('All')

  const groups = useMemo(() => ['All', ...new Set(reports.data?.map((r) => r.group) ?? [])], [reports.data])
  const visible = (reports.data ?? []).filter((r) => {
    const text = `${r.number} ${r.title} ${r.description} ${r.group}`.toLowerCase()
    return (group === 'All' || r.group === group) && search.toLowerCase().split(/\s+/).every((w) => text.includes(w))
  })
  const sections = groups.filter((g) => g !== 'All').map((g) => ({ name: g, items: visible.filter((r) => r.group === g) })).filter((s) => s.items.length > 0)

  if (reports.isLoading) return <PageLoading />
  return (
    <>
      <PageHeader title="Reports" description="Find a report, narrow it down with filters, then export it as a branded PDF or Excel (CSV)." />
      <div className="report-finder">
        <Search id="report-search" labelText="Search reports" placeholder="Search reports — e.g. stock, credit, R-07, supplier" size="lg"
          value={search} onChange={(e) => setSearch(e.target.value)} autoFocus />
        <div className="report-finder__groups">
          <ContentSwitcher size="md" selectedIndex={groups.indexOf(group)} onChange={({ name }) => setGroup(String(name))}>
            {groups.map((g) => <Switch key={g} name={g} text={g === 'All' ? `All (${reports.data?.length ?? 0})` : g} />)}
          </ContentSwitcher>
        </div>
      </div>

      {sections.length === 0 && <Empty title="No reports match your search" />}
      {sections.map((section) => (
        <section key={section.name} className="report-section">
          <h2 className="report-section__title">{section.name}<span>{section.items.length}</span></h2>
          <div className="report-grid">
            {section.items.map((r) => (
              <ClickableTile key={r.code} className="report-card" onClick={() => navigate(`/reports/${r.code}`)}>
                <div className="report-card__top">
                  <Tag type="blue" size="sm">{r.number}</Tag>
                  <ArrowRight size={16} className="report-card__arrow" />
                </div>
                <h3>{r.title}</h3>
                <p>{r.description}</p>
                {r.filters.length > 0 && (
                  <p className="report-card__filters">
                    Filter by {[...new Set(r.filters.map((f) => filterNames[f]).filter(Boolean))].join(', ').toLowerCase()}
                  </p>
                )}
              </ClickableTile>
            ))}
          </div>
        </section>
      ))}
    </>
  )
}
