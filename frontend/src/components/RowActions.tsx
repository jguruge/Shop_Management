import { Button } from '@carbon/react'
import { Edit, TrashCan } from '@carbon/icons-react'

// Edit / Delete icon buttons at the end of a table row; clicks don't open the row
export function RowActions({ name, onEdit, onDelete }: { name: string; onEdit?: () => void; onDelete?: () => void }) {
  return (
    <div className="row-actions" onClick={(e) => e.stopPropagation()}>
      {onEdit && <Button kind="ghost" size="sm" hasIconOnly renderIcon={Edit} iconDescription={`Edit ${name}`} tooltipPosition="left" onClick={onEdit} />}
      {onDelete && (
        <Button kind="ghost" size="sm" hasIconOnly renderIcon={TrashCan} iconDescription={`Delete ${name}`} tooltipPosition="left"
          className="row-actions__delete" onClick={onDelete} />
      )}
    </div>
  )
}
