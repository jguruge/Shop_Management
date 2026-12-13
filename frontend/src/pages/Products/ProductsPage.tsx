import { useEffect, useState, type FormEvent } from 'react'
import { productsApi, suppliersApi } from '../../api/products'
import type { CreateProductRequest, Product, Supplier } from '../../types/product'
import { formatCurrency } from '../../utils/format'

const emptyProduct = { name: '', sku: '', description: '', costPrice: '', listPrice: '', quantity: '', supplierId: '' }

export default function ProductsPage() {
  const [products, setProducts] = useState<Product[]>([])
  const [suppliers, setSuppliers] = useState<Supplier[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [productForm, setProductForm] = useState(emptyProduct)
  const [supplierForm, setSupplierForm] = useState({ name: 'Geethanie Motor Stores (Pvt) Ltd', phone: '071 689 6053', email: 'geethaniem@sltnet.lk', address: '179A–181, Panchikawatta Road, Colombo 10, Sri Lanka' })

  async function refresh() {
    const [items, vendors] = await Promise.all([productsApi.getAll(), suppliersApi.getAll()])
    setProducts(items)
    setSuppliers(vendors)
    if (vendors.some(v => v.name.toLowerCase() === 'geethanie motor stores (pvt) ltd'))
      setSupplierForm({ name: '', phone: '', email: '', address: '' })
  }

  useEffect(() => {
    refresh().catch((err: Error) => setError(err.message)).finally(() => setLoading(false))
  }, [])

  async function registerSupplier(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(''); setNotice('')
    try {
      const supplier = await suppliersApi.create({ ...supplierForm, phone: supplierForm.phone || null,
        email: supplierForm.email || null, address: supplierForm.address || null })
      setSuppliers((current) => [...current, supplier].sort((a, b) => a.name.localeCompare(b.name)))
      setProductForm((current) => ({ ...current, supplierId: String(supplier.id) }))
      setSupplierForm({ name: '', phone: '', email: '', address: '' })
      setNotice(`${supplier.name} registered. You can add products for this supplier now.`)
    } catch (err) { setError((err as Error).message) }
  }

  async function addProduct(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(''); setNotice('')
    const listPrice = Number(productForm.listPrice)
    const data: CreateProductRequest = {
      name: productForm.name.trim(), sku: productForm.sku.trim() || null,
      description: productForm.description.trim() || null, price: listPrice,
      costPrice: Number(productForm.costPrice), minimumPrice: listPrice, maximumPrice: listPrice,
      stockQuantity: Number(productForm.quantity), categoryId: null,
      supplierId: productForm.supplierId ? Number(productForm.supplierId) : null,
    }
    try {
      await productsApi.create(data)
      await refresh()
      setProductForm(emptyProduct)
      setNotice('Product added to inventory.')
    } catch (err) { setError((err as Error).message) }
  }

  if (loading) return <p>Loading products…</p>

  return <>
    <header className="page-heading"><div><p className="eyebrow">INVENTORY</p><h1>Products</h1><p className="muted">Manage supplier records, cost and list prices, and stock.</p></div><span className="count-badge">{products.length} products</span></header>
    {error && <p className="feedback error" role="alert">{error}</p>}
    {notice && <p className="feedback success" role="status">{notice}</p>}
    <div className="inventory-grid">
      <section className="panel">
        <h2>Register supplier</h2><p className="muted">Save a supplier before assigning its products.</p>
        <form className="form-grid" onSubmit={registerSupplier}>
          <label className="wide">Supplier name<input required value={supplierForm.name} onChange={e => setSupplierForm({...supplierForm,name:e.target.value})} /></label>
          <label>Phone<input value={supplierForm.phone} onChange={e => setSupplierForm({...supplierForm,phone:e.target.value})} /></label>
          <label>Email<input type="email" value={supplierForm.email} onChange={e => setSupplierForm({...supplierForm,email:e.target.value})} /></label>
          <label className="wide">Address<textarea rows={2} value={supplierForm.address} onChange={e => setSupplierForm({...supplierForm,address:e.target.value})} /></label>
          <button className="primary-button wide" type="submit">Register supplier</button>
        </form>
        <div className="supplier-summary"><strong>{suppliers.length} registered suppliers</strong>{suppliers.map(s => <div key={s.id}><span>{s.name}</span><small>{s.phone ?? 'No phone'}</small></div>)}</div>
      </section>
      <section className="panel">
        <h2>Add product</h2><p className="muted">Net amount is stored as cost price. Min and max start at list price.</p>
        <form className="form-grid" onSubmit={addProduct}>
          <label className="wide">Product name<input required value={productForm.name} onChange={e => setProductForm({...productForm,name:e.target.value})} /></label>
          <label>SKU / code<input value={productForm.sku} onChange={e => setProductForm({...productForm,sku:e.target.value})} /></label>
          <label>Supplier<select value={productForm.supplierId} onChange={e => setProductForm({...productForm,supplierId:e.target.value})}><option value="">Select supplier</option>{suppliers.map(s=><option key={s.id} value={s.id}>{s.name}</option>)}</select></label>
          <label>Net amount · cost price<input type="number" min="0" step="0.01" required value={productForm.costPrice} onChange={e => setProductForm({...productForm,costPrice:e.target.value})} /></label>
          <label>List price · min and max<input type="number" min="0" step="0.01" required value={productForm.listPrice} onChange={e => setProductForm({...productForm,listPrice:e.target.value})} /></label>
          <label>Quantity<input type="number" min="0" step="1" required value={productForm.quantity} onChange={e => setProductForm({...productForm,quantity:e.target.value})} /></label>
          <label className="wide">Description<textarea rows={2} value={productForm.description} onChange={e => setProductForm({...productForm,description:e.target.value})} /></label>
          <button className="primary-button wide" type="submit">Add to inventory</button>
        </form>
      </section>
    </div>
    <section className="panel product-list"><div className="section-heading"><div><h2>Product inventory</h2><p className="muted">Current quantities and supplier price details</p></div></div>
      <div className="table-wrap"><table><thead><tr><th>Product</th><th>Supplier</th><th>Cost</th><th>List / min–max</th><th>Quantity</th></tr></thead><tbody>
        {products.map(p=><tr key={p.id}><td><strong>{p.name}</strong><small>{p.description || p.sku || 'No description'}</small></td><td>{p.supplierName || suppliers.find(s=>s.id===p.supplierId)?.name || '—'}</td><td>{formatCurrency(p.costPrice)}</td><td>{formatCurrency(p.price)}<small>{formatCurrency(p.minimumPrice)} – {formatCurrency(p.maximumPrice)}</small></td><td><span className={p.stockQuantity <= 5 ? 'stock low' : 'stock'}>{p.stockQuantity}</span></td></tr>)}
        {!products.length && <tr><td colSpan={5} className="empty-state">No products yet. Register a supplier, then add your first product.</td></tr>}
      </tbody></table></div>
    </section>
  </>
}
