import { useState } from 'react'
import { Button, InlineNotification, Modal, NumberInput, Select, SelectItem, Stack, TextInput, Tile } from '@carbon/react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useAuth } from '../../auth/context'
import { KpiTile } from '../../components/Kpi'
import { PageHeader } from '../../components/PageHeader'
import { SimpleTable } from '../../components/SimpleTable'
import { PageLoading } from '../../components/States'
import { errorMessage } from '../../lib/api'
import { formatAmount, formatDateTime, formatMoney } from '../../lib/format'
import { expensesApi } from './api'

const notes = [5000, 2000, 1000, 500, 100, 50, 20, 10]

// srs/15 §15.2: open the drawer with a float, record cash in/out, close with a count
export default function CashDrawerPage() {
  const queryClient = useQueryClient()
  const { isManager } = useAuth()
  const [opening, setOpening] = useState(0)
  const [movement, setMovement] = useState<{ type: 'In' | 'Out'; amount: number; reason: string } | null>(null)
  const [closing, setClosing] = useState(false)
  const [counts, setCounts] = useState<Record<number, number>>({})
  const [coins, setCoins] = useState(0)

  const current = useQuery({ queryKey: ['cashSession'], queryFn: expensesApi.current })
  const sessions = useQuery({ queryKey: ['cashSessions'], queryFn: () => expensesApi.sessions() })
  const refresh = () => { queryClient.invalidateQueries({ queryKey: ['cashSession'] }); queryClient.invalidateQueries({ queryKey: ['cashSessions'] }) }
  const open = useMutation({ mutationFn: () => expensesApi.open(opening), onSuccess: refresh })
  const move = useMutation({ mutationFn: () => expensesApi.movement(current.data!.id, movement!), onSuccess: () => { setMovement(null); refresh() } })
  const counted = notes.reduce((s, n) => s + n * (counts[n] ?? 0), 0) + coins
  const close = useMutation({ mutationFn: () => expensesApi.close(current.data!.id, { countedCash: counted }), onSuccess: () => { setClosing(false); refresh() } })

  if (current.isLoading) return <PageLoading />
  const s = current.data
  return (
    <>
      <PageHeader title="Cash drawer" description="Day-end closing: the system works out the cash that should be in the drawer" />
      {!s ? (
        <Tile className="narrow-tile">
          <Stack gap={5}>
            <h3>Open the drawer</h3>
            {open.error && <InlineNotification kind="error" title={errorMessage(open.error)} lowContrast hideCloseButton />}
            <NumberInput id="float" label="Opening cash (float)" hideSteppers min={0} value={opening} onChange={(_e, { value }) => setOpening(Number(value) || 0)} />
            <Button onClick={() => open.mutate()} disabled={open.isPending}>Open drawer</Button>
          </Stack>
        </Tile>
      ) : (
        <Stack gap={5}>
          <p className="form-hint">Opened {formatDateTime(s.openedAt)} by {s.userName}</p>
          <div className="kpi-grid">
            <KpiTile label="Opening float" value={s.openingCash} />
            <KpiTile label="Cash sales" value={s.cashSales} />
            <KpiTile label="Cash collections" value={s.cashCollections} />
            <KpiTile label="Expenses & refunds" value={s.cashExpenses} />
            <KpiTile label="Cash in / out" value={s.cashIn - s.cashOut} />
            <KpiTile label="Expected in drawer" value={s.expectedCash} tone="warning" />
          </div>
          <div className="button-row">
            <Button kind="tertiary" onClick={() => setMovement({ type: 'Out', amount: 0, reason: '' })}>Cash in / out</Button>
            <Button onClick={() => setClosing(true)}>Close day</Button>
          </div>
          {s.movements.length > 0 && (
            <SimpleTable size="sm" title="Cash in / out" rows={s.movements} rowKey={(m) => m.id}
              columns={[
                { key: 't', header: 'Time', render: (m) => formatDateTime(m.createdAt) },
                { key: 'ty', header: 'Type', render: (m) => m.type },
                { key: 'r', header: 'Reason', render: (m) => m.reason },
                { key: 'a', header: 'Amount', align: 'end', render: (m) => formatAmount(m.amount) },
              ]} />
          )}
        </Stack>
      )}

      <div className="section-gap">
        <SimpleTable title={isManager ? 'Recent drawers (all users)' : 'My recent drawers'} rows={sessions.data?.filter((x) => x.closedAt)} rowKey={(x) => x.id} emptyText="No closed drawers yet."
          columns={[
            { key: 'o', header: 'Opened', render: (x) => formatDateTime(x.openedAt) },
            { key: 'u', header: 'User', render: (x) => x.userName },
            { key: 'e', header: 'Expected', align: 'end', render: (x) => formatAmount(x.expectedCash) },
            { key: 'c', header: 'Counted', align: 'end', render: (x) => formatAmount(x.countedCash) },
            { key: 'd', header: 'Difference', align: 'end', render: (x) => <span className={(x.difference ?? 0) < 0 ? 'text-negative' : ''}>{formatAmount(x.difference)}</span> },
          ]} />
      </div>

      <Modal open={!!movement} modalHeading="Cash in / out" primaryButtonText="Save" secondaryButtonText="Cancel" primaryButtonDisabled={!movement?.amount || !movement.reason}
        onRequestClose={() => setMovement(null)} onRequestSubmit={() => move.mutate()}>
        {movement && (
          <Stack gap={5}>
            {move.error && <InlineNotification kind="error" title={errorMessage(move.error)} lowContrast hideCloseButton />}
            <Select id="mt" labelText="Type" value={movement.type} onChange={(e) => setMovement({ ...movement, type: e.target.value as 'In' | 'Out' })}>
              <SelectItem value="Out" text="Cash out (owner withdrawal, bank deposit)" /><SelectItem value="In" text="Cash in (change top-up)" />
            </Select>
            <NumberInput id="ma" label="Amount" hideSteppers min={0} value={movement.amount} onChange={(_e, { value }) => setMovement({ ...movement, amount: Number(value) || 0 })} />
            <TextInput id="mr" labelText="Reason" value={movement.reason} onChange={(e) => setMovement({ ...movement, reason: e.target.value })} />
          </Stack>
        )}
      </Modal>

      <Modal open={closing} modalHeading="Close day — count the cash" primaryButtonText="Close drawer" secondaryButtonText="Cancel"
        onRequestClose={() => setClosing(false)} onRequestSubmit={() => close.mutate()} primaryButtonDisabled={close.isPending}>
        <Stack gap={4}>
          {close.error && <InlineNotification kind="error" title={errorMessage(close.error)} lowContrast hideCloseButton />}
          <div className="denominations">
            {notes.map((n) => (
              <NumberInput key={n} id={`n-${n}`} label={`Rs. ${n} ×`} hideSteppers min={0} size="sm" value={counts[n] ?? 0}
                onChange={(_e, { value }) => setCounts((c) => ({ ...c, [n]: Number(value) || 0 }))} />
            ))}
            <NumberInput id="coins" label="Coins (total)" hideSteppers min={0} size="sm" value={coins} onChange={(_e, { value }) => setCoins(Number(value) || 0)} />
          </div>
          <p>Counted <strong>{formatMoney(counted)}</strong> · expected <strong>{formatMoney(s?.expectedCash ?? 0)}</strong> ·
            difference <strong className={counted - (s?.expectedCash ?? 0) < 0 ? 'text-negative' : ''}>{formatMoney(counted - (s?.expectedCash ?? 0))}</strong></p>
        </Stack>
      </Modal>
    </>
  )
}
