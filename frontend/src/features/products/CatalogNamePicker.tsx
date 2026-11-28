import { useState } from 'react'
import { Button, Link, TextInput } from '@carbon/react'
import { Edit } from '@carbon/icons-react'
import { Typeahead } from '../../components/Typeahead'
import { productCatalogApi, type CatalogItem } from '../catalog/api'

interface Props {
  typeId: number
  typeName: string
  value: string
  onPick: (item: CatalogItem) => void
}

// Product name, picked from the names listed for the chosen product type (Configuration › Product creation)
export function CatalogNamePicker({ typeId, typeName, value, onPick }: Props) {
  const [changing, setChanging] = useState(false)
  if (value && !changing) {
    return (
      <div className="catalog-name">
        <TextInput id="name" labelText="Product name *" value={value} readOnly helperText={`From the ${typeName} list`} />
        <Button kind="ghost" size="md" renderIcon={Edit} onClick={() => setChanging(true)}>Change</Button>
      </div>
    )
  }
  return (
    <div className="catalog-name catalog-name--search">
      <Typeahead<CatalogItem> id="name" labelText="Product name *" autoFocus={changing}
        placeholder={`Search ${typeName} by name, code or vehicle…`}
        queryKey={['productCatalog', 'pick', typeId]}
        fetch={async (q) => (await productCatalogApi.list({ productTypeId: typeId, search: q, pageSize: 60 })).items}
        itemKey={(i) => i.id}
        onSelect={(i) => { onPick(i); setChanging(false) }}
        emptyText="Not in this type's list"
        renderItem={(i) => (
          <div className="typeahead-row">
            <div>
              <strong>{i.name}</strong>
              {i.code && <div className="typeahead-row__meta">{i.code}</div>}
              {i.applications && <div className="typeahead-row__meta">Fits: {i.applications}</div>}
            </div>
            <div className="typeahead-row__right">
              <div className="typeahead-row__meta">{i.registered ? 'Already registered' : 'Not registered yet'}</div>
            </div>
          </div>
        )} />
      <p className="form-hint">
        Not in the list? Add it under <Link href="/config/product-creation" target="_blank">Configuration › Product creation</Link>.
        {changing && <> <Link href="#" onClick={(e) => { e.preventDefault(); setChanging(false) }}>Keep “{value}”</Link></>}
      </p>
    </div>
  )
}
