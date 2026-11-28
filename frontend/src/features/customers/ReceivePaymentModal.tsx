import { useState } from 'react'
import { Checkbox, DatePicker, DatePickerInput, InlineNotification, Modal, NumberInput, Select, SelectItem, Stack, TextInput } from '@carbon/react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { errorMessage } from '../../lib/api'
import { formatAmount, formatDate, formatMoney } from '../../lib/format'
import { paymentMethods, type PaymentMethod } from '../../lib/types'
import { receivablesApi } from '../receivables/api'
import { customersApi, type Payment } from './api'

interface Props { open: boolean; customerId: number; customerName: string; onClose: () => void; onDone: (p: Payment) => void }

export function ReceivePaymentModal({ open, customerId, customerName, onClose, onDone }: Props) {
  const queryClient = useQueryClient()
  const [amount, setAmount] = useState(0)
  const [method, setMethod] = useState<PaymentMethod>('Cash')
  const [reference, setReference] = useState('')
  const [chequeNo, setChequeNo] = useState('')
  const [chequeDate, setChequeDate] = useState<string | undefined>()
  const [manual, setManual] = useState(false)
  const [alloc, setAlloc] = useState<Record<number, number>>({})
  const open_ = useQuery({ queryKey: ['credits', customerId, 'Open'], queryFn: () => receivablesApi.credits({ customerId, status: 'Open', pageSize: 100 }), enabled: open })

  const pay = useMutation({
    mutationFn: () => customersApi.pay(customerId, {
      amount, method, reference: reference || undefined, chequeNo: chequeNo || undefined, chequeDate,
      allocations: manual ? Object.entries(alloc).filter(([, a]) => a > 0).map(([id, a]) => ({ creditSaleId: Number(id), amount: a })) : undefined,
    }),
    onSuccess: (p) => {
      for (const key of [['customer', customerId], ['credits'], ['customers'], ['collection'], ['payments', customerId]]) queryClient.invalidateQueries({ queryKey: key })
      onDone(p)
    },
  })
  const outstanding = open_.data?.items.reduce((s, c) => s + c.balance, 0) ?? 0

  return (
    <Modal open={open} modalHeading={`Receive payment — ${customerName}`} primaryButtonText={pay.isPending ? 'Saving…' : 'Record payment'} secondaryButtonText="Cancel"
      primaryButtonDisabled={amount <= 0 || pay.isPending || (method === 'Cheque' && !chequeNo)} onRequestClose={onClose} onRequestSubmit={() => pay.mutate()}>
      <Stack gap={5}>
        {pay.error && <InlineNotification kind="error" title="Not recorded" subtitle={errorMessage(pay.error)} lowContrast hideCloseButton />}
        <p>Outstanding: <strong>{formatMoney(outstanding)}</strong></p>
        <div className="inline-row">
          <NumberInput id="amount" label="Amount (LKR)" min={0} hideSteppers value={amount} onChange={(_e, { value }) => setAmount(Number(value) || 0)} />
          <Select id="method" labelText="Method" value={method} onChange={(e) => setMethod(e.target.value as PaymentMethod)}>
            {paymentMethods.map((m) => <SelectItem key={m} value={m} text={m === 'BankTransfer' ? 'Bank transfer' : m} />)}
          </Select>
        </div>
        {method === 'Cheque' && (
          <div className="inline-row">
            <TextInput id="cheque" labelText="Cheque no. *" value={chequeNo} onChange={(e) => setChequeNo(e.target.value)} />
            <DatePicker datePickerType="single" dateFormat="Y-m-d" onChange={(d: Date[]) => setChequeDate(d[0]?.toLocaleDateString('en-CA'))}>
              <DatePickerInput id="chequeDate" labelText="Cheque date" placeholder="yyyy-mm-dd" />
            </DatePicker>
          </div>
        )}
        {(method === 'Card' || method === 'BankTransfer') && <TextInput id="ref" labelText="Reference" value={reference} onChange={(e) => setReference(e.target.value)} />}
        <Checkbox id="manual" labelText="Choose which bills to pay (otherwise oldest first)" checked={manual} onChange={(_e, { checked }) => setManual(checked)} />
        {manual && open_.data?.items.map((c) => (
          <NumberInput key={c.id} id={`a-${c.id}`} label={`${c.saleNo} · ${formatDate(c.saleDate)} · balance ${formatAmount(c.balance)}`} min={0} max={c.balance} hideSteppers
            value={alloc[c.id] ?? 0} onChange={(_e, { value }) => setAlloc((a) => ({ ...a, [c.id]: Number(value) || 0 }))} />
        ))}
        {amount > outstanding && outstanding >= 0 && <p className="form-hint">LKR {formatAmount(amount - outstanding)} will be kept as an advance for the next credit sale.</p>}
      </Stack>
    </Modal>
  )
}
