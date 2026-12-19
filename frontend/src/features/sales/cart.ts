import { useSyncExternalStore } from 'react'

// The current POS bill. Kept in localStorage so a scan on another page or a reload doesn't lose it (per device only).
export interface CartUnit {
  sellUnitId: number | null
  label: string
  factor: number
  sellingPrice: number
  minPrice: number
}

export interface CartLine {
  key: string
  productId: number | null
  name: string
  sku: string
  unitSymbol: string | null
  allowsDecimal: boolean
  stock: number
  garagePrice: number | null
  units: CartUnit[]
  // Selected selling unit (main unit when sellUnitId is null)
  sellUnitId: number | null
  unitLabel: string
  factor: number
  sellingPrice: number
  minPrice: number
  quantity: number
  unitPrice: number
  discount: number
}

export interface Cart {
  lines: CartLine[]
  customerId: number | null
  vehicleNo: string
  billDiscount: number
}

export interface HeldBill { id: string; label: string; savedAt: string; cart: Cart }

const KEY = 'shop.cart'
const HELD = 'shop.heldBills'
const emptyCart: Cart = { lines: [], customerId: null, vehicleNo: '', billDiscount: 0 }
const listeners = new Set<() => void>()

function load<T>(key: string, fallback: T): T {
  try {
    const raw = localStorage.getItem(key)
    return raw ? (JSON.parse(raw) as T) : fallback
  } catch {
    return fallback
  }
}

function save(key: string, value: unknown) {
  try {
    localStorage.setItem(key, JSON.stringify(value))
  } catch {
    // ignore: storage unavailable
  }
}

// Bills saved before selling units existed get the fields they now need
function upgrade(c: Cart): Cart {
  return {
    ...c,
    lines: c.lines.map((l) => {
      if (l.units && l.key) return l
      const main: CartUnit = { sellUnitId: null, label: l.unitSymbol ?? 'unit', factor: 1, sellingPrice: l.sellingPrice, minPrice: l.minPrice }
      return { ...l, key: `${l.productId}:main`, units: [main], sellUnitId: null, unitLabel: main.label, factor: 1 }
    }),
  }
}

let cart: Cart = upgrade(load(KEY, emptyCart))
let held: HeldBill[] = load<HeldBill[]>(HELD, []).map((h) => ({ ...h, cart: upgrade(h.cart) }))

function emit() {
  save(KEY, cart)
  save(HELD, held)
  listeners.forEach((l) => l())
}

export function setCart(update: (c: Cart) => Cart) {
  cart = update(cart)
  emit()
}

export function clearCart() {
  cart = emptyCart
  emit()
}

interface ProductLike {
  id: number; name: string; sku: string; unitSymbol: string | null; unitAllowsDecimal?: boolean; stockQuantity: number
  sellingPrice: number; minSellingPrice: number | null; garagePrice: number | null
  sellUnits?: { id: number; label: string; factor: number; sellingPrice: number; minSellingPrice: number | null }[]
}

export function unitsOf(p: ProductLike): CartUnit[] {
  return [
    { sellUnitId: null, label: p.unitSymbol ?? 'unit', factor: 1, sellingPrice: p.sellingPrice, minPrice: p.minSellingPrice ?? p.sellingPrice },
    ...(p.sellUnits ?? []).map((u) => ({ sellUnitId: u.id, label: u.label, factor: u.factor, sellingPrice: u.sellingPrice, minPrice: u.minSellingPrice ?? u.sellingPrice })),
  ]
}

export function addToCart(p: ProductLike, quantity = 1, sellUnitId: number | null = null) {
  setCart((c) => {
    const units = unitsOf(p)
    const unit = units.find((u) => u.sellUnitId === sellUnitId) ?? units[0]
    const key = `${p.id}:${unit.sellUnitId ?? 'main'}`
    const existing = c.lines.find((l) => l.key === key)
    if (existing) return { ...c, lines: c.lines.map((l) => (l.key === key ? { ...l, quantity: l.quantity + quantity } : l)) }
    return {
      ...c,
      lines: [...c.lines, {
        key, productId: p.id, name: p.name, sku: p.sku, unitSymbol: p.unitSymbol, allowsDecimal: p.unitAllowsDecimal ?? false,
        stock: p.stockQuantity, garagePrice: p.garagePrice, units, sellUnitId: unit.sellUnitId, unitLabel: unit.label, factor: unit.factor,
        sellingPrice: unit.sellingPrice, minPrice: unit.minPrice, quantity, unitPrice: unit.sellingPrice, discount: 0,
      }],
    }
  })
}

export function addManualLine(name: string, unit: string, quantity: number, unitPrice: number) {
  setCart((c) => ({ ...c, lines: [...c.lines, {
    key: `manual:${crypto.randomUUID()}`, productId: null, name, sku: '', unitSymbol: unit, allowsDecimal: true,
    stock: 0, garagePrice: null, units: [], sellUnitId: null, unitLabel: unit, factor: 1,
    sellingPrice: unitPrice, minPrice: 0, quantity, unitPrice, discount: 0,
  }] }))
}

// Switch a cart line to another selling unit (e.g. 1 L → 100 ml); its price follows the unit
export function changeLineUnit(key: string, sellUnitId: number | null) {
  setCart((c) => {
    const line = c.lines.find((l) => l.key === key)
    const unit = line?.units.find((u) => u.sellUnitId === sellUnitId)
    if (!line || line.productId === null || !unit) return c
    const newKey = `${line.productId}:${unit.sellUnitId ?? 'main'}`
    const others = c.lines.filter((l) => l.key !== key)
    const merge = others.find((l) => l.key === newKey)
    if (merge) return { ...c, lines: others.map((l) => (l.key === newKey ? { ...l, quantity: l.quantity + Math.max(1, Math.round(line.quantity)) } : l)) }
    return {
      ...c,
      lines: c.lines.map((l) => (l.key === key ? {
        ...l, key: newKey, sellUnitId: unit.sellUnitId, unitLabel: unit.label, factor: unit.factor, sellingPrice: unit.sellingPrice,
        minPrice: unit.minPrice, unitPrice: unit.sellingPrice, quantity: unit.sellUnitId ? Math.max(1, Math.round(l.quantity)) : l.quantity,
      } : l)),
    }
  })
}

// FR-SL-08: park the current bill and serve another customer
export function holdCart(label: string) {
  if (cart.lines.length === 0) return
  held = [...held, { id: crypto.randomUUID(), label, savedAt: new Date().toISOString(), cart }]
  cart = emptyCart
  emit()
}

export function resumeHeld(id: string) {
  const bill = held.find((h) => h.id === id)
  if (!bill) return
  held = held.filter((h) => h.id !== id)
  if (cart.lines.length > 0) held = [...held, { id: crypto.randomUUID(), label: 'Parked bill', savedAt: new Date().toISOString(), cart }]
  cart = bill.cart
  emit()
}

export function discardHeld(id: string) {
  held = held.filter((h) => h.id !== id)
  emit()
}

const subscribe = (l: () => void) => {
  listeners.add(l)
  return () => listeners.delete(l)
}

export const useCart = () => useSyncExternalStore(subscribe, () => cart)
export const useHeldBills = () => useSyncExternalStore(subscribe, () => held)
