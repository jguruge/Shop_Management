import { useState } from 'react'
import { Button, InlineNotification, Modal, Select, SelectItem, Stack, Tag } from '@carbon/react'
import { Renew, Send } from '@carbon/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useParams } from 'react-router-dom'
import { useAuth } from '../../auth/context'
import { KpiTile } from '../../components/Kpi'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { Empty, ErrorNotice, PageLoading } from '../../components/States'
import { errorMessage } from '../../lib/api'
import { formatAmount, formatDate, formatDateTime, whatsAppLink } from '../../lib/format'
import { ReceivePaymentModal } from '../customers/ReceivePaymentModal'
import { receivablesApi, type WeeklyAlert } from './api'

// srs/12 §12.1: end-of-week list of customers who haven't paid
export default function WeeklyAlertsPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { isManager } = useAuth()
  const [paying, setPaying] = useState<{ id: number; name: string } | null>(null)
  const [bulk, setBulk] = useState(false)
  const [language, setLanguage] = useState('en')
  const [message, setMessage] = useState<string | null>(null)

  const list = useQuery({ queryKey: ['weeklyAlerts'], queryFn: receivablesApi.weeklyAlerts })
  const alert = useQuery<WeeklyAlert | null>({
    queryKey: ['weeklyAlert', id ?? 'latest'],
    queryFn: () => (id ? receivablesApi.alert(Number(id)) : receivablesApi.latestAlert()),
  })
  const run = useMutation({
    mutationFn: receivablesApi.runAlert,
    onSuccess: (a) => { queryClient.invalidateQueries({ queryKey: ['weeklyAlerts'] }); navigate(`/receivables/weekly/${a.id}`) },
  })
  const remind = useMutation({
    mutationFn: () => receivablesApi.sendReminders(alert.data!.id, language),
    onSuccess: (r) => { setBulk(false); setMessage(`${r.sent} reminders sent${r.failed ? `, ${r.failed} failed` : ''}.`) },
  })

  const a = alert.data
  return (
    <>
      <PageHeader title="Weekly unpaid customers" crumbs={[{ label: 'Receivables', to: '/receivables' }]}
        description="Generated automatically at the end of every week (Saturday 18:00 by default — change it in Settings)."
        actions={<>
          {isManager && <Button kind="tertiary" renderIcon={Renew} onClick={() => run.mutate()} disabled={run.isPending}>Generate now</Button>}
          {isManager && a && a.lines.length > 0 && <Button renderIcon={Send} onClick={() => setBulk(true)}>Send reminders to all</Button>}
        </>} />
      {message && <InlineNotification kind="success" title={message} lowContrast onClose={() => setMessage(null)} />}
      {run.error && <ErrorNotice error={run.error} title="Could not generate" />}

      <div className="filter-bar">
        <Select id="week" labelText="Week" value={a?.id ?? ''} onChange={(e) => navigate(`/receivables/weekly/${e.target.value}`)}>
          {list.data?.map((w) => <SelectItem key={w.id} value={w.id} text={`Week ending ${formatDate(w.weekEnding)} — ${w.customerCount} customers`} />)}
        </Select>
      </div>

      {alert.isLoading ? <PageLoading /> : !a ? <Empty title="No weekly alert yet">The first one is created at the end of this week.</Empty> : (
        <Stack gap={5}>
          <div className="kpi-grid">
            <KpiTile label="Customers not paid" value={a.customerCount} format="number" />
            <KpiTile label="Outstanding" value={a.totalOutstanding} tone="warning" />
            <KpiTile label="Overdue" value={a.totalOverdue} tone="danger" />
          </div>
          <p className="form-hint">Week ending {formatDate(a.weekEnding)} · generated {formatDateTime(a.generatedAt)}</p>
          <SimpleTable rows={a.lines} rowKey={(l) => l.customerId} emptyText="Everyone has paid this week."
            columns={[
              { key: 'n', header: 'Customer', render: (l) => <><a href={`/customers/${l.customerId}`} onClick={(e) => { e.preventDefault(); navigate(`/customers/${l.customerId}`) }}><strong>{l.customerName}</strong></a>
                <div className="cell-sub">{l.products.slice(0, 4).join(', ')}{l.products.length > 4 && '…'}</div></> },
              { key: 'p', header: 'Phone', render: (l) => l.mobile },
              { key: 'o', header: 'Outstanding', align: 'end', render: (l) => formatAmount(l.outstanding) },
              { key: 'od', header: 'Overdue', align: 'end', render: (l) => (l.overdue ? <span className="text-negative">{formatAmount(l.overdue)}</span> : '—') },
              { key: 'old', header: 'Oldest unpaid', render: (l) => <>{formatDate(l.oldestUnpaidDate)} <span className="cell-sub">({l.daysSinceOldest} d)</span></> },
              { key: 'lp', header: 'Last payment', render: (l) => formatDate(l.lastPaymentDate) },
              { key: 'now', header: 'Owes now', align: 'end', render: (l) => (l.currentOutstanding === 0 ? <Tag type="green" size="sm">Paid</Tag> : formatAmount(l.currentOutstanding)) },
              { key: 'act', header: '', render: (l) => (
                <div className="row-actions">
                  <Button kind="ghost" size="sm" href={`tel:${l.mobile}`}>Call</Button>
                  <Button kind="ghost" size="sm" href={whatsAppLink(l.mobile, `Dear ${l.customerName}, your balance is LKR ${formatAmount(l.currentOutstanding)}. Please settle at your earliest. Thank you.`)} target="_blank">WhatsApp</Button>
                  {l.currentOutstanding > 0 && <Button kind="ghost" size="sm" onClick={() => setPaying({ id: l.customerId, name: l.customerName })}>Record payment</Button>}
                </div>
              ) },
            ]} />
        </Stack>
      )}

      {paying && <ReceivePaymentModal open customerId={paying.id} customerName={paying.name} onClose={() => setPaying(null)}
        onDone={(p) => { setPaying(null); setMessage(`${p.receiptNo} recorded.`); queryClient.invalidateQueries({ queryKey: ['weeklyAlert'] }) }} />}

      <Modal open={bulk} modalHeading="Send SMS reminders" primaryButtonText={remind.isPending ? 'Sending…' : 'Send'} secondaryButtonText="Cancel"
        onRequestClose={() => setBulk(false)} onRequestSubmit={() => remind.mutate()} primaryButtonDisabled={remind.isPending}>
        <Stack gap={5}>
          {remind.error && <InlineNotification kind="error" title="Failed" subtitle={errorMessage(remind.error)} lowContrast hideCloseButton />}
          <p>An SMS reminder goes to every customer on this list who still owes money. Each one is logged on the customer.</p>
          <Select id="lang" labelText="Language" value={language} onChange={(e) => setLanguage(e.target.value)}>
            <SelectItem value="en" text="English" /><SelectItem value="si" text="සිංහල (Sinhala)" />
          </Select>
        </Stack>
      </Modal>
    </>
  )
}
