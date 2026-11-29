export const DEFAULT_OIL_FILTER_MINIMUM_PERCENT = 89

const storageKey = 'shop-management.oil-filter-minimum-percent'

export function getOilFilterMinimumPercent(): number {
  const saved = window.localStorage.getItem(storageKey)
  if (saved == null) return DEFAULT_OIL_FILTER_MINIMUM_PERCENT

  const percent = Number(saved)
  return Number.isFinite(percent) && percent > 0 && percent <= 100
    ? percent
    : DEFAULT_OIL_FILTER_MINIMUM_PERCENT
}

export function saveOilFilterMinimumPercent(percent: number): void {
  if (!Number.isFinite(percent) || percent <= 0 || percent > 100) {
    throw new RangeError('The minimum selling percentage must be greater than 0 and no more than 100.')
  }
  window.localStorage.setItem(storageKey, String(percent))
}

export function oilFilterMinimumPrice(mrp: number, percent: number): number {
  return Math.round(mrp * percent) / 100
}
