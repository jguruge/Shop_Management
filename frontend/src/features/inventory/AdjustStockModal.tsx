import { useState } from 'react'
import { InlineNotification, Modal, NumberInput, Select, SelectItem, Stack, TextInput } from '@carbon/react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { errorMessage } from '../../lib/api'
import { splitWords } from '../../lib/format'
import { adjustmentReasons, inventoryApi, type AdjustmentReason } from './api'

interface Props { open: boolean; onClose: () => void; productId: number; productName: string; stock: number }

export function AdjustStockModal({ open, onClose, productId, productName, stock }: Props) {
  const queryClient = useQueryClient()
  const [reason, setReason] = useState<AdjustmentReason>('CountCorrection')
  const [quantity, setQuantity] = useState<number>(0)
  const [counted, setCounted] = useState<number | null>(null)
  const [note, setNote] = useState('')
  const adjust = useMutation({
    mutationFn: () => inventoryApi.adjust({ productId, quantity: reason === 'CountCorrection' && counted != null ? counted - stock : quantity, reason, note }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['product', productId] })
      queryClient.invalidateQueries({ queryKey: ['movements'] })
      queryClient.invalidateQueries({ queryKey: ['products'] })
      onClose()
    },
  })
  const removes = !['Found', 'CountCorrection'].includes(reason)
  return (
    <Modal open={open} modalHeading={`Adjust stock — ${productName}`} primaryButtonText={adjust.isPending ? 'Saving…' : 'Save adjustment'}
      secondaryButtonText="Cancel" onRequestClose={onClose} onRequestSubmit={() => adjust.mutate()} primaryButtonDisabled={adjust.isPending}>
      <Stack gap={5}>
        {adjust.error && <InlineNotification kind="error" title="Not saved" subtitle={errorMessage(adjust.error)} lowContrast hideCloseButton />}
        <p>Current stock: <strong>{stock}</strong></p>
        <Select id="reason" labelText="Reason" value={reason} onChange={(e) => setReason(e.target.value as AdjustmentReason)}>
          {adjustmentReasons.map((r) => <SelectItem key={r} value={r} text={splitWords(r)} />)}
        </Select>
        {reason === 'CountCorrection' ? (
          <NumberInput id="counted" label="Counted quantity" min={0} hideSteppers allowEmpty value={counted ?? ''}
            helperText={counted != null ? `Difference: ${(counted - stock).toFixed(3)}` : 'Enter what you counted on the shelf'}
            onChange={(_e, { value }) => setCounted(value === '' ? null : Number(value))} />
        ) : (
          <NumberInput id="qty" label={removes ? 'Quantity to remove (negative)' : 'Quantity found'} hideSteppers value={quantity}
            onChange={(_e, { value }) => setQuantity(Number(value))} />
        )}
        <TextInput id="note" labelText="Note" value={note} onChange={(e) => setNote(e.target.value)} />
      </Stack>
    </Modal>
  )
}
