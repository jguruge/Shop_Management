import { useState } from 'react'
import { Button, Search, Select, SelectItem, Tag } from '@carbon/react'
import { Add, ArrowRight } from '@carbon/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Link, useNavigate } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { Highlight } from '../../components/Highlight'
import { PageHeader } from '../../components/PageHeader'
import { Pager } from '../../components/SimpleTable'
import { Empty, ErrorNotice, TableLoading } from '../../components/States'
import { useDebounced } from '../../components/useDebounced'
import { formatAmount, formatNumber } from '../../lib/format'
import { catalogFinderApi, type CatalogFinderItem, type FinderFamily } from './api'

type TagType = 'blue' | 'teal' | 'cyan' | 'purple' | 'magenta' | 'warm-gray' | 'gray' | 'green' | 'red' | 'cool-gray'
const palette: TagType[] = ['blue', 'teal', 'cyan', 'purple', 'magenta', 'warm-gray', 'green', 'red', 'cool-gray']

interface FinderConfig {
  title: string
  list: string
  description: string
  placeholder: string
  one: string
  many: string
  groupAll: string
  groupLabel: (group: string) => string
  tag: (group: string) => string
  register: string
}

const finders: Record<FinderFamily, FinderConfig> = {
  bearings: {
    title: 'Bearing finder', list: 'NSK list · 27 May 2026',
    description: 'Type a bearing number to see which vehicles it fits, or type a vehicle to see which bearings fit it.',
    placeholder: 'Bearing number (6201, 30BD40, VBT17Z) or vehicle (Hiace, Corolla hub, Canter clutch)…',
    one: 'bearing', many: 'bearings', groupAll: 'All bearing types',
    groupLabel: (g) => (g === 'Other' ? 'Other brands' : `${g} bearings`),
    tag: (g) => (g === 'Other' ? 'Bearing' : `${g} bearing`), register: 'Register this bearing',
  },
  joints: {
    title: 'Joint finder', list: 'GMB list · 4 Jun 2026',
    description: 'Type a joint number to see which vehicles it fits, or type a vehicle to see which universal joints fit it.',
    placeholder: 'Joint number (GUT-12, GUN 27, gum93) or vehicle (Hiace, Canter, Navara, Elf)…',
    one: 'joint', many: 'joints', groupAll: 'All makes',
    groupLabel: (g) => g, tag: (g) => g, register: 'Register this joint',
  },
  washers: {
    title: 'Brake washer finder', list: 'Brake washer list',
    description: 'Type a washer number to see which vehicles it fits, or type a vehicle to see which brake washers fit it.',
    placeholder: 'Washer number (SC40453R, sc3023) or vehicle (Hiace rear, Corolla AE80, Elf front)…',
    one: 'washer', many: 'washers', groupAll: 'All cup sizes',
    groupLabel: (g) => `${g} cup`, tag: (g) => `${g} cup`, register: 'Register this washer',
  },
}

// Search a parts list from Product creation by part number or by vehicle
function CatalogFinderPage({ family }: { family: FinderFamily }) {
  const cfg = finders[family]
  const navigate = useNavigate()
  const { isManager } = useAuth()
  const [text, setText] = useState('')
  const [group, setGroup] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const search = useDebounced(text.trim(), 300)
  const q = { search: search || undefined, group: group || undefined, page, pageSize }
  const results = useQuery({ queryKey: ['catalogFinder', family, q], queryFn: () => catalogFinderApi.search(family, q), placeholderData: keepPreviousData })
  const groups = useQuery({ queryKey: ['catalogFinder', family, 'groups'], queryFn: () => catalogFinderApi.groups(family) })
  const tagOf = (g: string) => palette[Math.max(0, groups.data?.findIndex((x) => x.group === g) ?? 0) % palette.length]
  const words = search.split(/[\s,]+/).filter(Boolean)
  const total = results.data?.total ?? 0

  return (
    <>
      <PageHeader title={<>{cfg.title} <Tag type="blue" size="md">{cfg.list}</Tag></>} description={cfg.description} />

      <section className="filter-finder__search">
        <Search id={`${family}-search`} size="lg" autoFocus labelText={`${cfg.one} number or vehicle`} placeholder={cfg.placeholder}
          value={text} onChange={(e) => { setText(e.target.value); setPage(1) }} />
        <div className="filter-finder__row">
          <Select id={`${family}-group`} labelText={cfg.groupAll} hideLabel size="md" value={group} onChange={(e) => { setGroup(e.target.value); setPage(1) }}>
            <SelectItem value="" text={cfg.groupAll} />
            {groups.data?.map((g) => <SelectItem key={g.group} value={g.group} text={`${cfg.groupLabel(g.group)} (${g.count})`} />)}
          </Select>
        </div>
      </section>

      {results.error && <ErrorNotice error={results.error} />}
      <p className="filter-finder__count" aria-live="polite">
        {results.isLoading ? 'Searching…' : search
          ? `${formatNumber(total)} ${total === 1 ? `${cfg.one} matches` : `${cfg.many} match`} “${search}”`
          : `${formatNumber(total)} ${cfg.many} in the list`}
      </p>

      {results.isLoading ? <TableLoading columns={4} /> : total === 0 ? (
        <Empty title={`No ${cfg.one} matches`} />
      ) : (
        <div className={`filter-results${results.isFetching ? ' is-refreshing' : ''}`}>
          {results.data?.items.map((item) => (
            <FinderResult key={item.id} item={item} words={words} tag={cfg.tag(item.group)} tagType={tagOf(item.group)}
              register={isManager ? cfg.register : null} onRegister={() => navigate(`/products/new?catalog=${item.id}`)} />
          ))}
        </div>
      )}
      {total > 0 && <Pager page={page} pageSize={pageSize} total={total} onChange={(p, s) => { setPage(p); setPageSize(s) }} />}
    </>
  )
}

function FinderResult({ item, words, tag, tagType, register, onRegister }: {
  item: CatalogFinderItem; words: string[]; tag: string; tagType: TagType; register: string | null; onRegister: () => void
}) {
  // "Toyota: HIACE LH 50, 60" / "5/8\": CARINA REAR" shows the make or size once, as the tag, and the vehicles below
  const fits = item.applications?.startsWith(`${item.group}:`) ? item.applications.slice(item.group.length + 1).trim() : item.applications
  return (
    <article className="filter-result">
      <div className="filter-result__codes">
        <Tag type={tagType} size="sm">{tag}</Tag>
        <strong><Highlight text={item.code ?? item.name} words={words} /></strong>
        {item.brand && <span>{item.brand}</span>}
      </div>
      <div className="filter-result__fits">
        {fits ? <Highlight text={fits} words={words} /> : <span className="cell-sub">No vehicles listed</span>}
      </div>
      <div className="filter-result__shop">
        {item.products.length > 0 ? item.products.map((p) => (
          <Link key={p.id} to={`/products/${p.id}`} className="filter-result__product">
            <span>{p.stock > 0 ? <Tag type="green" size="sm">In stock {formatNumber(p.stock)}</Tag> : <Tag type="red" size="sm">Out of stock</Tag>}</span>
            <span>Our price LKR {formatAmount(p.sellingPrice)} <ArrowRight size={14} /></span>
          </Link>
        )) : (
          <>
            <span className="cell-sub">Not stocked yet</span>
            {register && <Button kind="ghost" size="sm" renderIcon={Add} onClick={onRegister}>{register}</Button>}
          </>
        )}
      </div>
    </article>
  )
}

export const BearingFinderPage = () => <CatalogFinderPage family="bearings" />
export const JointFinderPage = () => <CatalogFinderPage family="joints" />
export const BrakeWasherFinderPage = () => <CatalogFinderPage family="washers" />
