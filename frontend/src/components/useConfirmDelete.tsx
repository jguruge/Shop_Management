import { useState, type ReactNode } from 'react'
import { InlineNotification, Modal } from '@carbon/react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { errorMessage } from '../lib/api'

interface Options<T> {
  // e.g. "customer"
  what: string
  name: (item: T) => string
  remove: (item: T) => Promise<unknown>
  // Query keys to refresh afterwards
  invalidate: string[]
  onDeleted?: (item: T) => void
  note?: ReactNode
}

// Asks before deleting; if the server refuses (record in use) the reason is shown in the dialog
export function useConfirmDelete<T>(o: Options<T>) {
  const queryClient = useQueryClient()
  const [target, setTarget] = useState<T | null>(null)
  const remove = useMutation({
    mutationFn: (item: T) => o.remove(item),
    onSuccess: (_r, item) => {
      o.invalidate.forEach((key) => queryClient.invalidateQueries({ queryKey: [key] }))
      setTarget(null)
      o.onDeleted?.(item)
    },
  })
  const close = () => { setTarget(null); remove.reset() }

  const modal = (
    <Modal open={target !== null} danger size="sm" modalHeading={`Delete ${o.what}?`} primaryButtonText={remove.isPending ? 'Deleting…' : 'Delete'}
      secondaryButtonText="Cancel" primaryButtonDisabled={remove.isPending || remove.isError}
      onRequestClose={close} onRequestSubmit={() => target !== null && remove.mutate(target)}>
      {remove.error && <InlineNotification kind="error" title="Can't delete" subtitle={errorMessage(remove.error)} lowContrast hideCloseButton />}
      {target !== null && !remove.isError && <p><strong>{o.name(target)}</strong> will be permanently deleted. This can't be undone.</p>}
      {o.note && !remove.isError && <p className="form-hint">{o.note}</p>}
    </Modal>
  )
  return { ask: (item: T) => { remove.reset(); setTarget(item) }, modal }
}
