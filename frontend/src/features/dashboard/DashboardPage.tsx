import { useState } from 'react'
import { Button, Column, DatePicker, DatePickerInput, Grid, Tab, TabList, TabPanel, TabPanels, Tabs, Tag } from '@carbon/react'
import { Add, DocumentImport, Money, QrCode, UserFollow } from '@carbon/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { KpiTile } from '../../components/Kpi'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { ErrorNotice, PageLoading } from '../../components/States'
import { addDays, formatAmount, formatDate, formatNumber, roleLabel, todayIso } from '../../lib/format'
import { customerTypeLabel, type CustomerType } from '../customers/api'
import { dashboardApi, type Kpi } from './api'
import { ProfitView } from './ProfitView'
import { agingRamp, ChartCard, Donut, GroupedTimeBars, HorizontalBars, StackedTimeBars, TrendChart } from './charts'

const badWhenUp = new Set(['overdue', 'outstanding', 'payablesDue', 'lowStock', 'expenses'])
const tone = (k: Kpi): 'default' | 'warning' | 'danger' => (k.key === 'overdue' && k.value > 0 ? 'danger' : k.key === 'lowStock' && k.value > 0 ? 'warning' : 'default')

function KpiRow({ kpis }: { kpis: Kpi[] }) {
  return <div className="kpi-grid">{kpis.map((k) => <KpiTile key={k.key} label={k.label} value={k.value} previous={k.previous} format={k.format} tone={tone(k)} invert={badWhenUp.has(k.key)} />)}</div>
}

function QuickActions() {
  const navigate = useNavigate()
  const { isManager } = useAuth()
  return (
    <div className="button-row quick-actions">
      <Button renderIcon={Add} onClick={() => navigate('/pos')}>New sale</Button>
      <Button kind="tertiary" renderIcon={QrCode} onClick={() => navigate('/scan')}>Scan QR</Button>
      <Button kind="tertiary" renderIcon={Money} onClick={() => navigate('/receivables')}>Receive payment</Button>
      <Button kind="tertiary" renderIcon={UserFollow} onClick={() => navigate('/customers')}>Add customer</Button>
      {isManager && <Button kind="tertiary" renderIcon={DocumentImport} onClick={() => navigate('/purchasing/upload')}>Upload invoice</Button>}
    </div>
  )
}

function SellerView() {
  const navigate = useNavigate()
  const me = useQuery({ queryKey: ['dashboard', 'me'], queryFn: dashboardApi.me })
  if (me.isLoading) return <PageLoading />
  if (me.error || !me.data) return <ErrorNotice error={me.error} />
  const d = me.data
  return (
    <>
      <KpiRow kpis={d.kpis} />
      <Grid narrow className="chart-grid">
        <Column sm={4} md={8} lg={16}><ChartCard title="My sales — last 30 days"><TrendChart title="" data={d.mySalesTrend} /></ChartCard></Column>
        <Column sm={4} md={8} lg={10}>
          <SimpleTable title="My customers with overdue balance" size="sm" rows={d.myOverdueCustomers} rowKey={(r) => r.customerId}
            onRowClick={(r) => navigate(`/customers/${r.customerId}`)} emptyText="None of your customers are overdue."
            columns={[
              { key: 'n', header: 'Customer', render: (r) => <>{r.name}<div className="cell-sub">{r.mobile}</div></> },
              { key: 'o', header: 'Owes', align: 'end', render: (r) => formatAmount(r.outstanding) },
              { key: 'd', header: 'Days overdue', align: 'end', render: (r) => r.daysOverdue },
            ]} />
        </Column>
        <Column sm={4} md={8} lg={6}>
          <SimpleTable title="Low stock" size="sm" rows={d.lowStock} rowKey={(r) => r.name} emptyText="Stock levels are fine."
            columns={[
              { key: 'n', header: 'Product', render: (r) => r.name },
              { key: 's', header: 'Stock', align: 'end', render: (r) => formatNumber(r.value) },
            ]} />
        </Column>
      </Grid>
    </>
  )
}

function BusinessView({ from, to }: { from: string; to: string }) {
  const navigate = useNavigate()
  const q = useQuery({ queryKey: ['dashboard', 'business', from, to], queryFn: () => dashboardApi.business(from, to) })
  if (q.isLoading) return <PageLoading />
  if (q.error || !q.data) return <ErrorNotice error={q.error} />
  const d = q.data
  return (
    <>
      <KpiRow kpis={d.kpis} />
      <Grid narrow className="chart-grid">
        <Column sm={4} md={8} lg={10}><ChartCard title="Sales and gross profit"><TrendChart title="" data={d.salesTrend} /></ChartCard></Column>
        <Column sm={4} md={8} lg={6}><ChartCard title="Paid at sale vs credit"><Donut title="" data={d.cashVsCredit} center="Sales LKR" /></ChartCard></Column>
        <Column sm={4} md={8} lg={16}><ChartCard title="How customers paid"><StackedTimeBars title="" data={d.paymentMix} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Sales by category"><HorizontalBars title="" data={d.salesByCategory} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Gross profit by brand"><HorizontalBars title="" data={d.profitByBrand} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Lubricant litres sold (Caltex)"><HorizontalBars title="" data={d.lubricantLitres} valueLabel="Litres" /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Stock value by category (cost)"><HorizontalBars title="" data={d.stockValueByCategory} /></ChartCard></Column>
        <Column sm={4} md={8} lg={16}><ChartCard title="Cash flow by week — money in vs money out"><GroupedTimeBars title="" data={d.cashFlow} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Purchases by supplier"><HorizontalBars title="" data={d.purchasesBySupplier} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="What the shop owes suppliers"><HorizontalBars title="" data={d.payablesAging} colors={agingRamp.slice(1, 5)} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Expenses by type"><HorizontalBars title="" data={d.expensesByType} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Discounts given"><TrendChart title="" data={d.discounts} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}>
          <SimpleTable title="Top 10 products" size="sm" rows={d.topProducts} rowKey={(r) => r.productId} onRowClick={(r) => navigate(`/products/${r.productId}`)}
            columns={[
              { key: 'n', header: 'Product', render: (r) => r.name },
              { key: 'q', header: 'Qty', align: 'end', render: (r) => formatNumber(r.quantity) },
              { key: 'r', header: 'Revenue', align: 'end', render: (r) => formatAmount(r.revenue) },
              { key: 'p', header: 'Profit', align: 'end', render: (r) => formatAmount(r.profit) },
            ]} />
        </Column>
        <Column sm={4} md={8} lg={8}>
          <SimpleTable title="Slow / dead stock (no sale in 60 days)" size="sm" rows={d.slowStock} rowKey={(r) => r.productId} onRowClick={(r) => navigate(`/products/${r.productId}`)} emptyText="No slow stock."
            columns={[
              { key: 'n', header: 'Product', render: (r) => r.name },
              { key: 's', header: 'Stock', align: 'end', render: (r) => formatNumber(r.stock) },
              { key: 'v', header: 'Value', align: 'end', render: (r) => formatAmount(r.value) },
              { key: 'l', header: 'Last sold', render: (r) => formatDate(r.lastSold) },
            ]} />
        </Column>
        <Column sm={4} md={8} lg={16}>
          <SimpleTable title="Seller performance" size="sm" rows={d.sellers} rowKey={(r) => r.userId}
            columns={[
              { key: 'n', header: 'Seller', render: (r) => r.name },
              { key: 'b', header: 'Bills', align: 'end', render: (r) => r.bills },
              { key: 's', header: 'Sales', align: 'end', render: (r) => formatAmount(r.sales) },
              { key: 'a', header: 'Average bill', align: 'end', render: (r) => formatAmount(r.averageBill) },
              { key: 'd', header: 'Bill discounts', align: 'end', render: (r) => formatAmount(r.discounts) },
              { key: 'c', header: 'Credit given', align: 'end', render: (r) => formatAmount(r.creditGiven) },
              { key: 'm', header: 'Below-min approvals', align: 'end', render: (r) => r.belowMinApprovals },
            ]} />
        </Column>
      </Grid>
    </>
  )
}

function CustomerView({ from, to }: { from: string; to: string }) {
  const navigate = useNavigate()
  const q = useQuery({ queryKey: ['dashboard', 'customers', from, to], queryFn: () => dashboardApi.customers(from, to) })
  if (q.isLoading) return <PageLoading />
  if (q.error || !q.data) return <ErrorNotice error={q.error} />
  const d = q.data
  const mix = d.customerMix.map((m) => ({ ...m, name: customerTypeLabel[m.name as CustomerType] ?? m.name }))
  return (
    <>
      <KpiRow kpis={d.kpis} />
      <Grid narrow className="chart-grid">
        <Column sm={4} md={8} lg={8}><ChartCard title="Receivables aging (days overdue)"><HorizontalBars title="" data={d.aging} colors={agingRamp} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Collected vs new credit, per week"><TrendChart title="" data={d.collectionsTrend} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}>
          <SimpleTable title="Top debtors" size="sm" rows={d.topDebtors} rowKey={(r) => r.customerId} onRowClick={(r) => navigate(`/customers/${r.customerId}`)} emptyText="Nobody owes money."
            columns={[
              { key: 'n', header: 'Customer', render: (r) => <>{r.name}<div className="cell-sub">{r.mobile}</div></> },
              { key: 'o', header: 'Outstanding', align: 'end', render: (r) => formatAmount(r.outstanding) },
              { key: 'od', header: 'Overdue', align: 'end', render: (r) => (r.overdue ? <span className="text-negative">{formatAmount(r.overdue)}</span> : '—') },
              { key: 'd', header: 'Days', align: 'end', render: (r) => r.daysOverdue || '—' },
            ]} />
        </Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Weekly unpaid alert — outstanding and overdue at each week end"><TrendChart title="" data={d.weeklyAlertHistory} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}>
          <SimpleTable title="Top customers by sales" size="sm" rows={d.topCustomers} rowKey={(r) => r.customerId} onRowClick={(r) => navigate(`/customers/${r.customerId}`)}
            columns={[
              { key: 'n', header: 'Customer', render: (r) => r.name },
              { key: 'v', header: 'Visits', align: 'end', render: (r) => r.visits },
              { key: 'r', header: 'Revenue', align: 'end', render: (r) => formatAmount(r.revenue) },
              { key: 'p', header: 'Profit', align: 'end', render: (r) => formatAmount(r.profit) },
            ]} />
        </Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Sales by customer type"><HorizontalBars title="" data={mix} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="New vs returning customers per month"><StackedTimeBars title="" data={d.newVsReturning} /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Average days to pay, by customer type"><HorizontalBars title="" data={d.averageDaysToPay.map((x) => ({ ...x, name: customerTypeLabel[x.name as CustomerType] ?? x.name }))} valueLabel="Days" /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}><ChartCard title="Vehicles served (by make)"><HorizontalBars title="" data={d.vehiclesServed} valueLabel="Sales" /></ChartCard></Column>
        <Column sm={4} md={8} lg={8}>
          <SimpleTable title="Credit limit almost used (≥ 80%)" size="sm" rows={d.creditUtilisation} rowKey={(r) => r.customerId} onRowClick={(r) => navigate(`/customers/${r.customerId}`)} emptyText="No customer is near their limit."
            columns={[
              { key: 'n', header: 'Customer', render: (r) => r.name },
              { key: 'o', header: 'Outstanding', align: 'end', render: (r) => formatAmount(r.outstanding) },
              { key: 'l', header: 'Limit', align: 'end', render: (r) => formatAmount(r.creditLimit) },
              { key: 'p', header: 'Used', align: 'end', render: (r) => `${r.percent}%` },
            ]} />
        </Column>
        <Column sm={4} md={8} lg={8}>
          <SimpleTable title="Payment promises due this week" size="sm" rows={d.promisesDue} rowKey={(r) => r.customerId} onRowClick={(r) => navigate(`/customers/${r.customerId}`)} emptyText="No promises due."
            columns={[
              { key: 'n', header: 'Customer', render: (r) => <>{r.name}<div className="cell-sub">{r.note}</div></> },
              { key: 'd', header: 'Promised', render: (r) => formatDate(r.promiseDate) },
              { key: 'o', header: 'Owes', align: 'end', render: (r) => formatAmount(r.outstanding) },
            ]} />
        </Column>
      </Grid>
    </>
  )
}

export default function DashboardPage() {
  const { user, isManager } = useAuth()
  const [from, setFrom] = useState(addDays(todayIso(), -29))
  const [to, setTo] = useState(todayIso())
  const today = todayIso()
  const weekStart = addDays(today, -((new Date(today + 'T00:00:00Z').getUTCDay() + 6) % 7))
  const presets: [string, string][] = [
    ['Today', today], ['This week', weekStart], ['This month', today.slice(0, 8) + '01'], ['This year', today.slice(0, 5) + '01-01'],
    ['7 days', addDays(today, -6)], ['30 days', addDays(today, -29)], ['90 days', addDays(today, -89)],
  ]
  const active = to === today ? presets.find(([, start]) => start === from)?.[0] : undefined
  return (
    <>
      <PageHeader title={<>Dashboard <Tag type="blue" size="md">{roleLabel(user?.role ?? '')}</Tag></>} description={`Welcome, ${user?.fullName.split(' ')[0]}.`} />
      <QuickActions />
      {!isManager ? <SellerView /> : (
        <>
          <div className="filter-bar">
            {presets.map(([label, start]) => (
              <Button key={label} kind={label === active ? 'secondary' : 'ghost'} size="sm"
                onClick={() => { setFrom(start); setTo(today) }}>{label}</Button>
            ))}
            <DatePicker datePickerType="range" dateFormat="Y-m-d" value={[from, to]}
              onChange={(d: Date[]) => { if (d[0]) setFrom(d[0].toLocaleDateString('en-CA')); if (d[1]) setTo(d[1].toLocaleDateString('en-CA')) }}>
              <DatePickerInput id="df" labelText="From" size="sm" placeholder="yyyy-mm-dd" />
              <DatePickerInput id="dt" labelText="To" size="sm" placeholder="yyyy-mm-dd" />
            </DatePicker>
          </div>
          <Tabs>
            <TabList aria-label="Dashboard"><Tab>Shop &amp; accounts</Tab><Tab>Profit</Tab><Tab>Customers &amp; credit</Tab><Tab>My day</Tab></TabList>
            <TabPanels>
              <TabPanel><BusinessView from={from} to={to} /></TabPanel>
              <TabPanel><ProfitView from={from} to={to} /></TabPanel>
              <TabPanel><CustomerView from={from} to={to} /></TabPanel>
              <TabPanel><SellerView /></TabPanel>
            </TabPanels>
          </Tabs>
        </>
      )}
    </>
  )
}
