export const DEFAULT_OIL_FILTER_MINIMUM_PERCENT = 89
export const DEFAULT_OIL_FILTER_COST_PERCENT = 75

const minimumStorageKey = 'shop-management.oil-filter-minimum-percent'
const costStorageKey = 'shop-management.oil-filter-cost-percent'

function getPercent(key: string, fallback: number): number {
  const saved = window.localStorage.getItem(key)
  if (saved == null) return fallback

  const percent = Number(saved)
  return Number.isFinite(percent) && percent > 0 && percent <= 100
    ? percent
    : fallback
}

function savePercent(key: string, percent: number, label: string): void {
  if (!Number.isFinite(percent) || percent <= 0 || percent > 100) {
    throw new RangeError(`The ${label} must be greater than 0 and no more than 100.`)
  }
  window.localStorage.setItem(key, String(percent))
}

export const getOilFilterMinimumPercent = () => getPercent(minimumStorageKey, DEFAULT_OIL_FILTER_MINIMUM_PERCENT)
export const saveOilFilterMinimumPercent = (percent: number) => savePercent(minimumStorageKey, percent, 'minimum selling percentage')
export const getOilFilterCostPercent = () => getPercent(costStorageKey, DEFAULT_OIL_FILTER_COST_PERCENT)
export const saveOilFilterCostPercent = (percent: number) => savePercent(costStorageKey, percent, 'cost percentage')

export function oilFilterMinimumPrice(mrp: number, percent: number): number {
  return Math.round(mrp * percent) / 100
}

export function oilFilterCostPrice(mrp: number, percent: number): number {
  return Math.round(mrp * percent) / 100
}
