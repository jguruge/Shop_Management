interface Shop { name: string; address: string | null; phone: string | null; email?: string | null }

// Logo, wordmark and shop contact details with the navy/amber rule, as printed on bills and reports
export function BrandLetterhead({ shop }: { shop: Shop | undefined }) {
  return (
    <>
      <header className="report-doc__letterhead">
        <img src="/brand/logo-mark.png" alt="" className="report-doc__mark" />
        <img src="/brand/logo-wordmark.png" alt={shop?.name ?? 'Shop logo'} className="report-doc__wordmark" />
        {shop && (
          <div className="report-doc__shop">
            <strong>{shop.name}</strong>
            {shop.address && <span>{shop.address}</span>}
            {shop.phone && <span>Tel: {shop.phone}</span>}
            {shop.email && <span>{shop.email}</span>}
          </div>
        )}
      </header>
      <div className="report-doc__rule" />
    </>
  )
}
