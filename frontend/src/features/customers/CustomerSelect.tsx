import { useState } from 'react'
import { Button, Tag } from '@carbon/react'
import { Close, UserFollow } from '@carbon/icons-react'
import { Typeahead } from '../../components/Typeahead'
import { formatMoney } from '../../lib/format'
import { CustomerFormModal } from './CustomerFormModal'
import { customersApi, customerTypeLabel, type CustomerDetail, type CustomerListItem } from './api'

interface Props {
  customerId: number | null
  customer: CustomerDetail | null | undefined
  onChange: (customerId: number | null, firstVehicle?: string) => void
}

// Customer field: dropdown of customers on click, search as you type, "+ Add new customer" inside the list
export function CustomerSelect({ customerId, customer, onChange }: Props) {
  const [adding, setAdding] = useState<string | null>(null)

  return (
    <div className="customer-select">
      {customerId && !customer ? (
        <div className="customer-select__chosen"><div><p className="cds--label">Customer</p><span className="cell-sub">Loading…</span></div></div>
      ) : customer ? (
        <div className="customer-select__chosen">
          <div>
            <p className="cds--label">Customer</p>
            <strong>{customer.name}</strong>
            <span className="cell-sub">{customer.code} · {customer.mobile} · {customerTypeLabel[customer.type]}</span>
          </div>
          <Button kind="ghost" size="sm" hasIconOnly renderIcon={Close} iconDescription="Change customer" onClick={() => onChange(null)} />
        </div>
      ) : (
        <>
        <p className="cds--label">Customer</p>
        <Typeahead<CustomerListItem>
          id="customer" labelText="Customer" placeholder="Click to choose, or type name, mobile or vehicle no."
          queryKey={['customers', 'typeahead']}
          fetch={async (q) => (await customersApi.list({ search: q, pageSize: 20 })).items}
          itemKey={(c) => c.id}
          onSelect={(c) => onChange(c.id, c.vehicles[0])}
          emptyText="No customer found"
          renderItem={(c) => (
            <div className="typeahead-row">
              <div>
                <strong>{c.name}</strong>{c.status === 'Blocked' && <> <Tag type="red" size="sm">Blocked</Tag></>}
                <div className="typeahead-row__meta">{c.mobile} · {customerTypeLabel[c.type]}{c.vehicles.length > 0 && ` · ${c.vehicles.join(', ')}`}</div>
              </div>
              <div className="typeahead-row__right">
                {c.outstanding > 0 ? <span className="text-negative">Owes {formatMoney(c.outstanding)}</span> : c.creditAllowed ? <span className="typeahead-row__meta">Credit OK</span> : null}
              </div>
            </div>
          )}
          footer={{ label: <><UserFollow size={16} /> Add new customer</>, onSelect: (q) => setAdding(q) }}
        />
        </>
      )}
      <CustomerFormModal open={adding !== null} quick initialName={/\d{6,}/.test(adding ?? '') ? '' : adding ?? ''} onClose={() => setAdding(null)}
        onSaved={(c) => { setAdding(null); onChange(c.id, c.vehicles[0]?.vehicleNo) }} />
    </div>
  )
}
