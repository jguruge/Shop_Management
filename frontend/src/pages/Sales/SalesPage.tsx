import { useEffect, useState, type FormEvent } from 'react'
import { apiRequest } from '../../api/client'
import { formatCurrency } from '../../utils/format'

interface SaleRow { id: number; createdAt: string; customerName: string | null; paymentMethod: string; totalAmount: number; itemCount: number }

export default function SalesPage() {
  const [rows, setRows] = useState<SaleRow[]>([])
  const [search, setSearch] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [payment, setPayment] = useState('')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')

  async function findSales(event?: FormEvent<HTMLFormElement>) {
    event?.preventDefault()
    setLoading(true); setError('')
    const params = new URLSearchParams()
    if (search.trim()) params.set('search', search.trim())
    if (from) params.set('from', from)
    if (to) params.set('to', to)
    if (payment) params.set('paymentMethod', payment)
    try { setRows(await apiRequest<SaleRow[]>(`/sales?${params.toString()}`)) }
    catch (err) { setError((err as Error).message) }
    finally { setLoading(false) }
  }

  useEffect(() => { void findSales() }, [])

  return <>
    <header className="page-heading"><div><p className="eyebrow">TRANSACTIONS</p><h1>Sales finder</h1><p className="muted">Find sales by date, payment method, customer, or sale number.</p></div></header>
    <section className="panel finder-panel">
      <form className="finder-form" onSubmit={findSales}>
        <label className="search-field">Customer or sale ID<input placeholder="Search name or sale #" value={search} onChange={e=>setSearch(e.target.value)} /></label>
        <label>From<input type="date" value={from} onChange={e=>setFrom(e.target.value)} /></label>
        <label>To<input type="date" value={to} onChange={e=>setTo(e.target.value)} /></label>
        <label>Payment<select value={payment} onChange={e=>setPayment(e.target.value)}><option value="">All methods</option><option value="Cash">Cash</option><option value="Card">Card</option><option value="BankTransfer">Bank transfer</option></select></label>
        <div className="filter-actions"><button className="primary-button" type="submit">Find sales</button><button className="quiet-button" type="button" onClick={()=>{setSearch('');setFrom('');setTo('');setPayment(''); setLoading(true); setError(''); apiRequest<SaleRow[]>('/sales').then(setRows).catch((err: Error)=>setError(err.message)).finally(()=>setLoading(false))}}>Clear</button></div>
      </form>
    </section>
    {error && <p className="feedback error" role="alert">{error}</p>}
    <section className="panel product-list"><div className="section-heading"><div><h2>Matching sales</h2><p className="muted">{loading ? 'Searching…' : `${rows.length} ${rows.length === 1 ? 'sale' : 'sales'} found`}</p></div></div>
      <div className="table-wrap"><table><thead><tr><th>Sale</th><th>Date and time</th><th>Customer</th><th>Payment</th><th>Items</th><th>Total</th></tr></thead><tbody>
        {rows.map(s=><tr key={s.id}><td><strong>#{s.id}</strong></td><td>{new Date(s.createdAt).toLocaleString()}</td><td>{s.customerName || 'Walk-in'}</td><td><span className="payment-tag">{s.paymentMethod.replace('BankTransfer','Bank transfer')}</span></td><td>{s.itemCount}</td><td><strong>{formatCurrency(s.totalAmount)}</strong></td></tr>)}
        {!loading && rows.length === 0 && <tr><td colSpan={6} className="empty-state">No sales match these filters.</td></tr>}
      </tbody></table></div>
    </section>
  </>
}
