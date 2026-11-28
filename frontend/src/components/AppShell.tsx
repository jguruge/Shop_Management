import { Fragment, useEffect, useState } from 'react'
import {
  Header, HeaderGlobalAction, HeaderGlobalBar, HeaderMenuButton, HeaderPanel,
  SideNav, SideNavItems, SideNavLink, SkipToContent, Theme, Button,
} from '@carbon/react'
import {
  Analytics, Archive, Box, FolderOpen, Car, Catalog, Category, CircleDash, Gears, DataTable, Dashboard, DocumentImport, DocumentPdf, ListChecked, Logout,
  Money, Notification, NotificationNew, Partnership, Printer, Product, QrCode, RadioButtonChecked, Receipt, RecentlyViewed, Ruler, Security, Settings, ShoppingCartArrowUp, ShoppingCartPlus,
  Filter, Store, Tag, Upload, User, UserAvatar, UserMultiple, Wallet, WarningAlt,
} from '@carbon/icons-react'
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { Link, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/context'
import { notificationsApi } from '../features/notifications/api'
import { productsApi } from '../features/products/api'
import { customersApi } from '../features/customers/api'
import { Typeahead } from './Typeahead'
import { formatMoney } from '../lib/format'
import { formatDateTime, roleLabel } from '../lib/format'

type NavItem = { to: string; label: string; icon: typeof Dashboard; manager?: boolean; admin?: boolean }
type NavSection = { label?: string; items: NavItem[]; manager?: boolean; admin?: boolean }

// Flat links grouped under section headings
const nav: NavSection[] = [
  { items: [{ to: '/', label: 'Dashboard', icon: Dashboard }] },
  {
    label: 'Sales', items: [
      { to: '/pos', label: 'New sale', icon: ShoppingCartPlus }, { to: '/sales', label: 'Sales history', icon: Receipt },
      { to: '/scan', label: 'Scan QR', icon: QrCode },
    ],
  },
  {
    label: 'Customers', items: [
      { to: '/customers', label: 'Customers', icon: UserMultiple }, { to: '/receivables', label: 'Receivables', icon: Money },
      { to: '/receivables/weekly', label: 'Weekly unpaid alerts', icon: WarningAlt },
    ],
  },
  {
    label: 'Products', items: [
      { to: '/products', label: 'Product list', icon: Box }, { to: '/products/new', label: 'Register product', icon: Tag, manager: true },
      { to: '/products/price-list', label: 'Generate price list', icon: DocumentPdf, manager: true },
      { to: '/products/labels', label: 'Print labels', icon: Printer }, { to: '/products/import', label: 'Import / bulk price', icon: Upload, manager: true },
    ],
  },
  {
    label: 'Finder', items: [
      { to: '/products/filters', label: 'Filter finder', icon: Filter }, { to: '/finder/bearings', label: 'Bearing finder', icon: CircleDash },
      { to: '/finder/joints', label: 'Joint finder', icon: Gears }, { to: '/finder/washers', label: 'Brake washer finder', icon: RadioButtonChecked },
    ],
  },
  {
    label: 'Stock & purchasing', manager: true, items: [
      { to: '/inventory', label: 'Stock movements', icon: RecentlyViewed }, { to: '/inventory/reorder', label: 'Reorder suggestions', icon: ListChecked },
      { to: '/purchasing/upload', label: 'Upload invoice', icon: DocumentImport }, { to: '/purchasing/invoices', label: 'Purchase invoices', icon: DataTable },
      { to: '/purchasing/requests', label: 'Purchase requests', icon: ShoppingCartArrowUp },
      { to: '/purchasing/suppliers', label: 'Suppliers', icon: Partnership },
    ],
  },
  {
    label: 'Finance', items: [
      { to: '/expenses', label: 'Expenses', icon: Wallet }, { to: '/expenses/cash', label: 'Cash drawer', icon: Archive },
      { to: '/reports', label: 'Reports', icon: Analytics },
    ],
  },
  {
    label: 'Documents', items: [{ to: '/documents', label: 'Documents', icon: FolderOpen }],
  },
  {
    label: 'Configuration', manager: true, items: [
      { to: '/config/categories', label: 'Categories', icon: Category }, { to: '/config/types', label: 'Product types', icon: Catalog },
      { to: '/config/product-creation', label: 'Product creation', icon: Product },
      { to: '/config/brands', label: 'Brands', icon: Tag }, { to: '/config/units', label: 'Units', icon: Ruler },
      { to: '/config/vehicles', label: 'Vehicles', icon: Car },
    ],
  },
  {
    label: 'Administration', admin: true, items: [
      { to: '/admin/users', label: 'Users & roles', icon: User }, { to: '/admin/settings', label: 'Settings', icon: Settings },
      { to: '/admin/audit', label: 'Audit log', icon: Security },
    ],
  },
]
const allLinks = nav.flatMap((s) => s.items.map((i) => i.to))

export default function AppShell() {
  const { user, logout, isManager, isAdmin } = useAuth()
  const { pathname } = useLocation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [panel, setPanel] = useState<'notifications' | 'user' | null>(null)

  const notifications = useQuery({ queryKey: ['notifications'], queryFn: notificationsApi.list, refetchInterval: 60_000 })
  const readAll = useMutation({ mutationFn: notificationsApi.readAll, onSuccess: () => queryClient.invalidateQueries({ queryKey: ['notifications'] }) })
  const readOne = useMutation({ mutationFn: notificationsApi.read, onSuccess: () => queryClient.invalidateQueries({ queryKey: ['notifications'] }) })

  const allowed = (x: { manager?: boolean; admin?: boolean }) => (!x.admin || isAdmin) && (!x.manager || isManager)
  const matches = (to: string) => (to === '/' ? pathname === '/' : pathname === to || pathname.startsWith(to + '/'))
  const activeLink = allLinks.filter(matches).sort((x, y) => y.length - x.length)[0]

  // The side nav stays mounted across pages, so it keeps its scroll position.
  // When a page is opened directly (or from elsewhere), bring its link into view.
  const [navOpen, setNavOpen] = useState(false)
  useEffect(() => {
    const list = document.querySelector<HTMLElement>('.app-nav .cds--side-nav__items')
    const link = list?.querySelector<HTMLElement>('.cds--side-nav__link--current')
    if (!list || !link) return
    const l = link.getBoundingClientRect()
    const c = list.getBoundingClientRect()
    if (l.top < c.top + 8 || l.bottom > c.bottom - 8) list.scrollTop += l.top - c.top - c.height / 3
  }, [activeLink])
  const unread = notifications.data?.unread ?? 0

  // Global search: products and customers in one dropdown
  type Hit = { kind: 'heading' | 'product' | 'customer'; id: number; title: string; meta: string; right?: string }
  const searchAll = async (q: string): Promise<Hit[]> => {
    const [products, customers] = await Promise.all([
      productsApi.list({ search: q, pageSize: 6 }),
      customersApi.list({ search: q, pageSize: 5 }),
    ])
    const hits: Hit[] = []
    if (products.items.length) hits.push({ kind: 'heading', id: -1, title: 'Products', meta: '' },
      ...products.items.map((p) => ({ kind: 'product' as const, id: p.id, title: p.name, meta: `${p.sku} · ${p.stockQuantity} ${p.unit ?? ''} in stock`, right: formatMoney(p.sellingPrice) })))
    if (customers.items.length) hits.push({ kind: 'heading', id: -2, title: 'Customers', meta: '' },
      ...customers.items.map((c) => ({ kind: 'customer' as const, id: c.id, title: c.name, meta: c.mobile, right: c.outstanding > 0 ? `Owes ${formatMoney(c.outstanding)}` : undefined })))
    return hits
  }

  return (
    <>
      <Theme theme="g100">
        <Header aria-label="Shop Management" className="app-header">
          <SkipToContent />
          <HeaderMenuButton aria-label={navOpen ? 'Close menu' : 'Open menu'} onClick={() => setNavOpen((o) => !o)}
            isActive={navOpen} aria-expanded={navOpen} />
          <Link to="/" className="app-brand"><Store size={24} /><span>Shop Management</span></Link>
          <div className="header-search" role="search">
            <Typeahead<Hit> id="global-search" size="sm" labelText="Search" placeholder="Search products, customers, sales…"
              queryKey={['globalSearch']} fetch={searchAll} itemKey={(h) => `${h.kind}-${h.id}`} isHeading={(h) => h.kind === 'heading'}
              onSelect={(h) => navigate(h.kind === 'product' ? `/products/${h.id}` : `/customers/${h.id}`)}
              onEnter={(q) => navigate(`/search?q=${encodeURIComponent(q)}`)}
              footer={{ label: 'See all results (products, customers, sales) →', onSelect: (q) => navigate(`/search?q=${encodeURIComponent(q)}`) }}
              renderItem={(h) => h.kind === 'heading' ? h.title : (
                <div className="typeahead-row">
                  <div><strong>{h.title}</strong><div className="typeahead-row__meta">{h.meta}</div></div>
                  {h.right && <div className="typeahead-row__right">{h.right}</div>}
                </div>
              )} />
          </div>
          <HeaderGlobalBar>
            <HeaderGlobalAction aria-label="Scan QR" className="header-action--wide" onClick={() => navigate('/scan')} tooltipAlignment="center">
              <QrCode size={20} />
            </HeaderGlobalAction>
            <HeaderGlobalAction aria-label={unread ? `${unread} unread notifications` : 'Notifications'} isActive={panel === 'notifications'}
              onClick={() => setPanel(panel === 'notifications' ? null : 'notifications')} tooltipAlignment="center">
              {unread ? <NotificationNew size={20} /> : <Notification size={20} />}
              {unread > 0 && <span className="header-badge">{unread > 99 ? '99+' : unread}</span>}
            </HeaderGlobalAction>
            <HeaderGlobalAction aria-label="Log out" className="header-action--wide" onClick={() => { logout(); navigate('/login') }} tooltipAlignment="center">
              <Logout size={20} />
            </HeaderGlobalAction>
            <HeaderGlobalAction aria-label="Account" isActive={panel === 'user'} onClick={() => setPanel(panel === 'user' ? null : 'user')} tooltipAlignment="end">
              <UserAvatar size={20} />
            </HeaderGlobalAction>
          </HeaderGlobalBar>

          <HeaderPanel expanded={panel === 'notifications'} aria-label="Notifications" className="notifications-panel">
            <div className="panel-head">
              <h4>Notifications</h4>
              {unread > 0 && <Button kind="ghost" size="sm" onClick={() => readAll.mutate()}>Mark all read</Button>}
            </div>
            {notifications.data?.items.length === 0 && <p className="panel-empty">No notifications yet.</p>}
            <ul>
              {notifications.data?.items.map((n) => (
                <li key={n.id} className={n.isRead ? 'is-read' : ''}>
                  <button type="button" onClick={() => {
                    if (!n.isRead) readOne.mutate(n.id)
                    setPanel(null)
                    if (n.link) navigate(n.link)
                  }}>
                    <strong>{n.title}</strong>
                    {n.body && <span>{n.body}</span>}
                    <small>{formatDateTime(n.createdAt)}</small>
                  </button>
                </li>
              ))}
            </ul>
          </HeaderPanel>

          <HeaderPanel expanded={panel === 'user'} aria-label="Account" className="user-panel">
            <div className="user-panel__info">
              <strong>{user?.fullName}</strong>
              <span>{user?.username} · {roleLabel(user?.role ?? '')}</span>
            </div>
            <Button kind="ghost" size="sm" onClick={() => { setPanel(null); navigate('/account') }}>Account &amp; approval PIN</Button>
            <Button kind="ghost" size="sm" onClick={() => { setPanel(null); navigate('/change-password') }}>Change password</Button>
            <Button kind="ghost" size="sm" renderIcon={Logout} onClick={() => { logout(); navigate('/login') }}>Log out</Button>
          </HeaderPanel>

        </Header>
      </Theme>
        <SideNav aria-label="Side navigation" className="app-nav" expanded={navOpen} onSideNavBlur={() => setNavOpen(false)} onOverlayClick={() => setNavOpen(false)}>
          <SideNavItems>
            {nav.filter(allowed).map((section, i) => (
              <Fragment key={section.label ?? i}>
                {section.label && <li className="app-nav__heading">{section.label}</li>}
                {section.items.filter(allowed).map((item) => (
                  <SideNavLink key={item.to} as={Link} to={item.to} renderIcon={item.icon} isActive={item.to === activeLink} onClick={() => setNavOpen(false)}>
                    {item.label}
                  </SideNavLink>
                ))}
              </Fragment>
            ))}
          </SideNavItems>
        </SideNav>
      <main id="main-content" className="app-content" onClick={() => panel && setPanel(null)}>
        <Outlet />
      </main>
    </>
  )
}

