import type { ReactNode } from 'react'
import { Breadcrumb, BreadcrumbItem } from '@carbon/react'
import { Link } from 'react-router-dom'

interface Props {
  title: ReactNode
  description?: ReactNode
  actions?: ReactNode
  crumbs?: { label: string; to: string }[]
}

export function PageHeader({ title, description, actions, crumbs }: Props) {
  return (
    <div className="page-header">
      {crumbs && (
        <Breadcrumb noTrailingSlash className="page-header__crumbs">
          {crumbs.map((c) => (
            <BreadcrumbItem key={c.to}>
              <Link to={c.to}>{c.label}</Link>
            </BreadcrumbItem>
          ))}
        </Breadcrumb>
      )}
      <div className="page-header__row">
        <div>
          <h1>{title}</h1>
          {description && <p className="page-header__description">{description}</p>}
        </div>
        {actions && <div className="page-header__actions">{actions}</div>}
      </div>
    </div>
  )
}
