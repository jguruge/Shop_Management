import { Button, Select, SelectItem, Tag } from '@carbon/react'
import { Renew } from '@carbon/icons-react'
import { useState } from 'react'
import { Typeahead } from '../../components/Typeahead'
import { formatAmount } from '../../lib/format'
import { filterCatalogApi, filterCodes, filterKindLabel, splitApplications, type FilterCatalogItem, type FilterKind } from './api'

interface Props {
  // Suggested from the product type / category name, e.g. "Oil Filters" → Oil
  kind?: FilterKind
  value: FilterCatalogItem | null | undefined
  onChange: (item: FilterCatalogItem | null) => void
}

// Choose the filter from the Sakura list; its compatible vehicles come with it
export function FilterPicker({ kind, value, onChange }: Props) {
  const [searchKind, setSearchKind] = useState<FilterKind | ''>(kind ?? '')
  const effectiveKind = searchKind || undefined

  if (value) return <FilterCard item={value} onChange={() => onChange(null)} />

  return (
    <div className="filter-picker">
      <div className="inline-row">
        <Typeahead<FilterCatalogItem> id="filter-pick" labelText="Find the filter in the Sakura list" autoFocus={false}
          placeholder="Type the filter code (SC-101, C-1121) or a vehicle (Hiace, Axio)…"
          queryKey={['filterCatalog', 'pick', effectiveKind]}
          fetch={async (q) => (await filterCatalogApi.search({ search: q || undefined, kind: effectiveKind, pageSize: 25 })).items}
          itemKey={(f) => f.id} onSelect={onChange} emptyText="No filter matches — try the other code or a vehicle name"
          renderItem={(f) => (
            <div className="typeahead-row">
              <div>
                <strong>{filterCodes(f).main}</strong>{filterCodes(f).alt && <> · {filterCodes(f).alt}</>} <span className="typeahead-row__meta">{filterKindLabel[f.kind]}</span>
                <div className="typeahead-row__meta">{f.makeGroup}: {f.applications || '—'}</div>
              </div>
              {f.listPrice != null && <div className="typeahead-row__right">LKR {formatAmount(f.listPrice)}</div>}
            </div>
          )} />
        <Select id="filter-pick-kind" labelText="Type" value={searchKind} onChange={(e) => setSearchKind(e.target.value as FilterKind | '')}>
          <SelectItem value="" text="All types" />
          {(Object.keys(filterKindLabel) as FilterKind[]).map((k) => <SelectItem key={k} value={k} text={filterKindLabel[k]} />)}
        </Select>
      </div>
      <p className="form-hint">Picking the filter fills in its codes, list price and the vehicles it fits — no need to tick vehicles by hand.</p>
    </div>
  )
}

// The chosen filter: its codes and the vehicles it fits (read-only on the product page)
export function FilterCard({ item, onChange }: { item: FilterCatalogItem; onChange?: () => void }) {
  const fits = splitApplications(item.applications)
  return (
    <div className="filter-chosen">
      <div className="filter-chosen__head">
        <div>
          <Tag type="blue" size="sm">{item.brand} · {filterKindLabel[item.kind]}</Tag>
          <h4>{filterCodes(item).main}{filterCodes(item).alt && <span> · {filterCodes(item).alt}</span>}{item.crossReference && <small> (also {item.crossReference})</small>}</h4>
          <p>{item.makeGroup}{item.listPrice != null && ` · list price LKR ${formatAmount(item.listPrice)}`}</p>
        </div>
        {onChange && <Button kind="ghost" size="sm" renderIcon={Renew} onClick={onChange}>Change filter</Button>}
      </div>
      <p className="filter-chosen__label">Fits these vehicles</p>
      {fits.length > 0
        ? <ul className="filter-chosen__fits">{fits.map((v, i) => <li key={i}>{v}</li>)}</ul>
        : <p className="cell-sub">The price list doesn't name vehicles for this filter.</p>}
    </div>
  )
}
