import type { EffiArticle } from '../../api/types'

export function stockLabel(a: EffiArticle): string {
  if (!a.managesStock || a.stockHere === null) return 'sin control de stock'
  return `${formatQty(a.stockHere)} en esta sede`
}

export function formatQty(n: number): string {
  return Number.isInteger(n) ? String(n) : n.toLocaleString('es-CO', { maximumFractionDigits: 2 })
}
