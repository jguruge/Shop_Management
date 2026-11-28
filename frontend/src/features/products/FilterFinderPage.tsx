import { useState } from 'react'
import { Button, ContentSwitcher, Search, Select, SelectItem, Switch, Tag } from '@carbon/react'
import { Add, ArrowRight, DocumentImport } from '@carbon/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Link, useNavigate } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { Highlight } from '../../components/Highlight'
import { PageHeader } from '../../components/PageHeader'
import { Pager } from '../../components/SimpleTable'
import { Empty, ErrorNotice, TableLoading } from '../../components/States'
import { useDebounced } from '../../components/useDebounced'
import { formatAmount, formatNumber } from '../../lib/format'
import { filterCatalogApi, filterCodes, filterKindLabel, splitApplications, type FilterCatalogItem, type FilterKind } from './api'

const kinds: (FilterKind | 'All')[] = ['All', 'Oil', 'Fuel', 'Air', 'Cabin', 'Hydraulic', 'FuelWater', 'Other']
const kindTag: Record<FilterKind, 'blue' | 'teal' | 'cyan' | 'purple' | 'magenta' | 'warm-gray' | 'gray'> = {
  Oil: 'blue', Fuel: 'teal', Air: 'cyan', Cabin: 'purple', Hydraulic: 'magenta', FuelWater: 'warm-gray', Other: 'gray',
}

// Search the Sakura filter list by filter code (which vehicles does it fit?) or by vehicle (which filters fit it?)
export default function FilterFinderPage() {
  const navigate = useNavigate()
  const { isManager } = useAuth()
  const [text, setText] = useState('')
  const [kind, setKind] = useState<FilterKind | 'All'>('All')
  const [make, setMake] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const search = useDebounced(text.trim(), 300)
  const q = { search: search || undefined, kind: kind === 'All' ? undefined : kind, make: make || undefined, page, pageSize }
  const results = useQuery({ queryKey: ['filterCatalog', q], queryFn: () => filterCatalogApi.search(q), placeholderData: keepPreviousData })
  const makes = useQuery({ queryKey: ['filterCatalogMakes', kind], queryFn: () => filterCatalogApi.makes(kind === 'All' ? undefined : kind) })
  const words = search.split(/[\s,/]+/).filter(Boolean)
  const total = results.data?.total ?? 0

  return (
    <>
      <PageHeader title={<>Filter finder <Tag type="blue" size="md">Sakura list · 25 Apr 2024</Tag></>}
        description="Type a filter code to see which vehicles it fits, or type a vehicle to see which filters fit it."
        actions={isManager && <Button kind="tertiary" renderIcon={DocumentImport} onClick={() => navigate('/products/filters/updates')}>Update from new price list</Button>} />

      <section className="filter-finder__search">
        <Search id="filter-search" size="lg" autoFocus labelText="Filter code or vehicle"
          placeholder="Filter code (SC-101, C-1121) or vehicle (Hiace, Axio, Canter 4D34, Toyota Hilux)…"
          value={text} onChange={(e) => { setText(e.target.value); setPage(1) }} />
        <div className="filter-finder__row">
          <div className="filter-finder__kinds">
            <ContentSwitcher size="md" selectedIndex={kinds.indexOf(kind)} onChange={({ name }) => { setKind(name as FilterKind | 'All'); setMake(''); setPage(1) }}>
              {kinds.map((k) => <Switch key={k} name={k} text={k === 'All' ? 'All filters' : filterKindLabel[k].replace(' filter', '')} />)}
            </ContentSwitcher>
          </div>
          <Select id="filter-make" labelText="Make" hideLabel size="md" value={make} onChange={(e) => { setMake(e.target.value); setPage(1) }}>
            <SelectItem value="" text="All makes" />
            {makes.data?.map((m) => <SelectItem key={m.make} value={m.make} text={`${m.make} (${m.count})`} />)}
          </Select>
        </div>
      </section>

      {results.error && <ErrorNotice error={results.error} />}
      <p className="filter-finder__count" aria-live="polite">
        {results.isLoading ? 'Searching…' : search
          ? `${formatNumber(total)} filter${total === 1 ? '' : 's'} match “${search}”`
          : `${formatNumber(total)} filters in the list`}
      </p>

      {results.isLoading ? <TableLoading columns={4} /> : total === 0 ? (
        <Empty title="No filter matches" />
      ) : (
        <div className={`filter-results${results.isFetching ? ' is-refreshing' : ''}`}>
          {results.data?.items.map((f) => <FilterResult key={f.id} f={f} words={words} isManager={isManager} onRegister={() => navigate(`/products/new?filter=${f.id}`)} />)}
        </div>
      )}
      {total > 0 && <Pager page={page} pageSize={pageSize} total={total} onChange={(p, s) => { setPage(p); setPageSize(s) }} />}
    </>
  )
}

function FilterResult({ f, words, isManager, onRegister }: { f: FilterCatalogItem; words: string[]; isManager: boolean; onRegister: () => void }) {
  const fits = splitApplications(f.applications)
  const codes = filterCodes(f)
  return (
    <article className="filter-result">
      <div className="filter-result__codes">
        <Tag type={kindTag[f.kind]} size="sm">{filterKindLabel[f.kind]}</Tag>
        <strong><Highlight text={codes.main} words={words} /></strong>
        {codes.alt && <span>Sakura <Highlight text={codes.alt} words={words} /></span>}
        {f.crossReference && <span className="cell-sub">also {f.crossReference}</span>}
      </div>
      <div className="filter-result__fits">
        <span className="filter-result__make"><Highlight text={f.makeGroup} words={words} /></span>
        {fits.length === 0 ? <span className="cell-sub">No vehicles listed</span> : (
          <ul>{fits.map((v, i) => <li key={i}><Highlight text={v} words={words} /></li>)}</ul>
        )}
      </div>
      <div className="filter-result__shop">
        {f.listPrice != null && <span className="filter-result__price">List LKR {formatAmount(f.listPrice)}</span>}
        {f.products.length > 0 ? f.products.map((p) => (
          <Link key={p.id} to={`/products/${p.id}`} className="filter-result__product">
            <span>{p.stock > 0 ? <Tag type="green" size="sm">In stock {formatNumber(p.stock)}</Tag> : <Tag type="red" size="sm">Out of stock</Tag>}</span>
            <span>Our price LKR {formatAmount(p.sellingPrice)} <ArrowRight size={14} /></span>
          </Link>
        )) : (
          <>
            <span className="cell-sub">Not stocked yet</span>
            {isManager && <Button kind="ghost" size="sm" renderIcon={Add} onClick={onRegister}>Register this filter</Button>}
          </>
        )}
      </div>
    </article>
  )
}
