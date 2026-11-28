import { lazy, Suspense } from 'react'
import { QueryClientProvider } from '@tanstack/react-query'
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom'
import { AuthProvider } from './auth/AuthProvider'
import { RequireAdmin, RequireAuth, RequireManager } from './auth/RequireAuth'
import LoginPage from './auth/LoginPage'
import ChangePasswordPage from './auth/ChangePasswordPage'
import AppShell from './components/AppShell'
import { PageLoading } from './components/States'
import { queryClient } from './lib/queryClient'

const page = <T,>(load: () => Promise<{ default: T }>) => lazy(load as () => Promise<{ default: React.ComponentType }>)
const named = <K extends string>(load: () => Promise<Record<K, React.ComponentType>>, name: K) => lazy(() => load().then((m) => ({ default: m[name] })))

const Dashboard = page(() => import('./features/dashboard/DashboardPage'))
const Pos = page(() => import('./features/sales/PosPage'))
const SalesList = page(() => import('./features/sales/SalesListPage'))
const SaleDetail = page(() => import('./features/sales/SaleDetailPage'))
const Scan = page(() => import('./features/qr/ScanPage'))
const QrResult = page(() => import('./features/qr/QrResultPage'))
const Products = page(() => import('./features/products/ProductListPage'))
const ProductForm = page(() => import('./features/products/ProductFormPage'))
const ProductDetail = page(() => import('./features/products/ProductDetailPage'))
const Labels = page(() => import('./features/products/LabelsPage'))
const FilterFinder = page(() => import('./features/products/FilterFinderPage'))
const PriceListUpdates = page(() => import('./features/products/PriceListUpdatesPage'))
const PriceListReview = page(() => import('./features/products/PriceListReviewPage'))
const Import = page(() => import('./features/products/ImportPage'))
const Customers = page(() => import('./features/customers/CustomersPage'))
const CustomerDetail = page(() => import('./features/customers/CustomerDetailPage'))
const Receivables = page(() => import('./features/receivables/ReceivablesPage'))
const WeeklyAlerts = page(() => import('./features/receivables/WeeklyAlertsPage'))
const Movements = page(() => import('./features/inventory/MovementsPage'))
const Reorder = page(() => import('./features/inventory/ReorderPage'))
const Suppliers = page(() => import('./features/purchasing/SuppliersPage'))
const SupplierDetail = page(() => import('./features/purchasing/SupplierDetailPage'))
const PurchaseInvoices = page(() => import('./features/purchasing/PurchaseInvoicesPage'))
const PurchaseRequests = page(() => import('./features/purchasing/PurchaseRequestsPage'))
const PurchaseRequest = page(() => import('./features/purchasing/PurchaseRequestPage'))
const PurchaseInvoice = page(() => import('./features/purchasing/PurchaseInvoicePage'))
const UploadInvoice = page(() => import('./features/purchasing/UploadInvoicePage'))
const Expenses = page(() => import('./features/expenses/ExpensesPage'))
const CashDrawer = page(() => import('./features/expenses/CashDrawerPage'))
const Reports = page(() => import('./features/reports/ReportsPage'))
const ReportView = page(() => import('./features/reports/ReportViewPage'))
const Categories = page(() => import('./features/catalog/CategoriesPage'))
const ProductTypes = page(() => import('./features/catalog/ProductTypesPage'))
const ProductCatalog = page(() => import('./features/catalog/ProductCatalogPage'))
const BearingFinder = named(() => import('./features/catalog/CatalogFinderPage'), 'BearingFinderPage')
const JointFinder = named(() => import('./features/catalog/CatalogFinderPage'), 'JointFinderPage')
const BrakeWasherFinder = named(() => import('./features/catalog/CatalogFinderPage'), 'BrakeWasherFinderPage')
const Documents = page(() => import('./features/documents/DocumentsPage'))
const PriceList = page(() => import('./features/products/PriceListPage'))
const ProductTypeDetail = page(() => import('./features/catalog/ProductTypeDetailPage'))
const Brands = named(() => import('./features/catalog/ReferencePages'), 'BrandsPage')
const Units = named(() => import('./features/catalog/ReferencePages'), 'UnitsPage')
const Vehicles = named(() => import('./features/catalog/ReferencePages'), 'VehiclesPage')
const Users = page(() => import('./features/admin/UsersPage'))
const Settings = page(() => import('./features/admin/SettingsPage'))
const Audit = page(() => import('./features/admin/AuditLogPage'))
const Account = page(() => import('./features/admin/AccountPage'))
const Search = page(() => import('./features/admin/SearchPage'))

export default function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <AuthProvider>
          <Suspense fallback={<PageLoading />}>
            <Routes>
              <Route path="/login" element={<LoginPage />} />
              <Route element={<RequireAuth />}>
                <Route path="/change-password" element={<ChangePasswordPage />} />
                <Route element={<AppShell />}>
                  <Route path="/" element={<Dashboard />} />
                  <Route path="/pos" element={<Pos />} />
                  <Route path="/sales" element={<SalesList />} />
                  <Route path="/sales/:id" element={<SaleDetail />} />
                  <Route path="/scan" element={<Scan />} />
                  <Route path="/p/:code" element={<QrResult />} />
                  <Route path="/products" element={<Products />} />
                  <Route path="/products/labels" element={<Labels />} />
                  <Route path="/products/filters" element={<FilterFinder />} />
                  <Route path="/finder/bearings" element={<BearingFinder />} />
                  <Route path="/finder/joints" element={<JointFinder />} />
                  <Route path="/finder/washers" element={<BrakeWasherFinder />} />
                  <Route path="/documents" element={<Documents />} />
                  <Route path="/products/filters/updates" element={<PriceListUpdates />} />
                  <Route path="/products/filters/updates/:id" element={<PriceListReview />} />
                  <Route path="/products/:id" element={<ProductDetail />} />
                  <Route path="/customers" element={<Customers />} />
                  <Route path="/customers/:id" element={<CustomerDetail />} />
                  <Route path="/receivables" element={<Receivables />} />
                  <Route path="/receivables/weekly" element={<WeeklyAlerts />} />
                  <Route path="/receivables/weekly/:id" element={<WeeklyAlerts />} />
                  <Route path="/expenses" element={<Expenses />} />
                  <Route path="/expenses/cash" element={<CashDrawer />} />
                  <Route path="/reports" element={<Reports />} />
                  <Route path="/reports/:code" element={<ReportView />} />
                  <Route path="/account" element={<Account />} />
                  <Route path="/search" element={<Search />} />
                  <Route element={<RequireManager />}>
                    <Route path="/products/new" element={<ProductForm />} />
                    <Route path="/products/:id/edit" element={<ProductForm />} />
                    <Route path="/products/import" element={<Import />} />
                    <Route path="/products/price-list" element={<PriceList />} />
                    <Route path="/inventory" element={<Movements />} />
                    <Route path="/inventory/reorder" element={<Reorder />} />
                    <Route path="/purchasing/upload" element={<UploadInvoice />} />
                    <Route path="/purchasing/invoices" element={<PurchaseInvoices />} />
                    <Route path="/purchasing/invoices/:id" element={<PurchaseInvoice />} />
                    <Route path="/purchasing/requests" element={<PurchaseRequests />} />
                    <Route path="/purchasing/requests/:id" element={<PurchaseRequest />} />
                    <Route path="/purchasing/suppliers" element={<Suppliers />} />
                    <Route path="/purchasing/suppliers/:id" element={<SupplierDetail />} />
                    <Route path="/config/categories" element={<Categories />} />
                    <Route path="/config/types" element={<ProductTypes />} />
                    <Route path="/config/product-creation" element={<ProductCatalog />} />
                    <Route path="/config/types/:id" element={<ProductTypeDetail />} />
                    <Route path="/config/brands" element={<Brands />} />
                    <Route path="/config/units" element={<Units />} />
                    <Route path="/config/vehicles" element={<Vehicles />} />
                  </Route>
                  <Route element={<RequireAdmin />}>
                    <Route path="/admin/users" element={<Users />} />
                    <Route path="/admin/settings" element={<Settings />} />
                    <Route path="/admin/audit" element={<Audit />} />
                  </Route>
                </Route>
              </Route>
              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </Suspense>
        </AuthProvider>
      </BrowserRouter>
    </QueryClientProvider>
  )
}
