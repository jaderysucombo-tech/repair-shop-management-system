import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { effiApi } from '../../api/endpoints'
import { errorMessage } from '../../api/http'
import type { EffiArticle } from '../../api/types'
import { Input, Spinner } from '../../components/ui'
import { cn } from '../../lib/cn'
import { money } from '../../lib/format'
import { useDebounced } from '../../lib/hooks'
import { formatQty, stockLabel } from './format'

/** Type-ahead over the Effi ERP catalog (reference, barcode or name) with the stock of this shop's warehouse. */
export function EffiArticlePicker({ onSelect, placeholder = 'Buscar repuesto en Effi por referencia, código o nombre…', autoFocus }: {
  onSelect: (article: EffiArticle) => void
  placeholder?: string
  autoFocus?: boolean
}) {
  const [q, setQ] = useState('')
  const [open, setOpen] = useState(false)
  const debounced = useDebounced(q.trim(), 350)
  const query = useQuery({
    queryKey: ['effi', 'articles', debounced],
    queryFn: () => effiApi.articles(debounced),
    enabled: open && debounced.length >= 2,
    staleTime: 30_000,
    retry: false,
  })
  const items = query.data ?? []

  return (
    <div className="relative">
      <Input
        value={q}
        autoFocus={autoFocus}
        placeholder={placeholder}
        onChange={(e) => {
          setQ(e.target.value)
          setOpen(true)
        }}
        onFocus={() => setOpen(true)}
        onBlur={() => setTimeout(() => setOpen(false), 150)}
        aria-label={placeholder}
      />
      {open && debounced.length >= 2 ? (
        <ul className="absolute z-30 mt-1 max-h-80 w-full overflow-y-auto rounded-lg border border-slate-200 bg-white py-1 text-sm shadow-lg">
          {query.isError ? (
            <li className="px-3 py-2 text-red-700">{errorMessage(query.error)}</li>
          ) : query.isFetching && items.length === 0 ? (
            <li className="flex items-center gap-2 px-3 py-2 text-slate-500">
              <Spinner className="h-4 w-4" /> Consultando Effi…
            </li>
          ) : items.length === 0 ? (
            <li className="px-3 py-2 text-slate-500">Sin resultados en Effi.</li>
          ) : (
            items.map((a) => {
              const out = a.managesStock && (a.stockHere ?? 0) <= 0
              return (
                <li key={a.id}>
                  <button
                    type="button"
                    className="flex w-full items-start justify-between gap-3 px-3 py-2 text-left hover:bg-slate-50"
                    onMouseDown={(e) => e.preventDefault()}
                    onClick={() => {
                      onSelect(a)
                      setQ('')
                      setOpen(false)
                    }}
                  >
                    <span>
                      <span className="font-medium text-slate-900">{a.description}</span>
                      <span className="block text-xs text-slate-500">
                        {[a.reference, a.brand].filter(Boolean).join(' · ')}
                        {a.stock.filter((s) => !s.isThisShop && s.stock > 0).length > 0
                          ? ` · otras sedes: ${a.stock.filter((s) => !s.isThisShop && s.stock > 0).map((s) => `${s.sucursalName ?? s.sucursal} (${formatQty(s.stock)})`).join(', ')}`
                          : ''}
                      </span>
                    </span>
                    <span className="shrink-0 text-right">
                      <span className="block">{a.suggestedPrice !== null ? money(a.suggestedPrice, 'COP') : '—'}</span>
                      <span className={cn('block text-xs', out ? 'text-red-600' : 'text-emerald-700')}>{stockLabel(a)}</span>
                    </span>
                  </button>
                </li>
              )
            })
          )}
        </ul>
      ) : null}
    </div>
  )
}
