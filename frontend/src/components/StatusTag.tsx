import { Tag } from '@carbon/react'
import { splitWords } from '../lib/format'

type TagType = 'red' | 'magenta' | 'purple' | 'blue' | 'cyan' | 'teal' | 'green' | 'gray' | 'cool-gray' | 'warm-gray' | 'high-contrast' | 'outline'

const colours: Record<string, TagType> = {
  Active: 'green', Completed: 'green', Paid: 'green', Posted: 'green', InStock: 'green', Done: 'green', Ok: 'green',
  Draft: 'gray', Pending: 'gray', Processing: 'blue', Unpaid: 'magenta', PartiallyPaid: 'purple',
  Overdue: 'red', Out: 'red', Failed: 'red', Blocked: 'red', Voided: 'red', Reversed: 'red', WrittenOff: 'warm-gray',
  Low: 'magenta', Inactive: 'cool-gray', Reading: 'blue', Ready: 'purple', Applied: 'green', Discarded: 'cool-gray', Sent: 'blue', Returned: 'cool-gray', PartiallyReturned: 'teal', Cancelled: 'cool-gray',
}

const labels: Record<string, string> = { InStock: 'In stock', Out: 'Out of stock', Low: 'Low stock', Reading: 'Reading…', Ready: 'Ready for review' }

export function StatusTag({ status, size = 'sm' }: { status: string; size?: 'sm' | 'md' }) {
  return <Tag type={colours[status] ?? 'gray'} size={size}>{labels[status] ?? splitWords(status)}</Tag>
}
