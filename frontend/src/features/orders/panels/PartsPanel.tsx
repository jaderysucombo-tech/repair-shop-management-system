import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { effiApi } from '../../../api/endpoints'
import { errorMessage } from '../../../api/http'
import type { EffiArticle, EffiCustomer, OrderEffi, RepairOrder } from '../../../api/types'
import { useSession } from '../../../auth/session'
import { Alert, Badge, Button, Card, Checkbox, EmptyState, Field, Input, Loading, Table, Td, Th } from '../../../components/ui'
import { dateTime, money, parseAmount } from '../../../lib/format'
import { useDebounced } from '../../../lib/hooks'
import { EffiArticlePicker } from '../../effi/EffiArticlePicker'
import { formatQty, stockLabel } from '../../effi/format'

/** Parts and labor from Effi ERP on the order, and the Effi sales remission created when the repair is finished. */
export function PartsPanel({ order }: { order: RepairOrder }) {
  const { can } = useSession()
  const queryClient = useQueryClient()
  const key = ['order', order.id, 'effi']
  const effi = useQuery({ queryKey: key, queryFn: () => effiApi.order(order.id) })
  const [article, setArticle] = useState<EffiArticle | null>(null)
  const [qty, setQty] = useState('1')
  const [price, setPrice] = useState('')
  const [isLabor, setIsLabor] = useState(false)

  const setData = (data: OrderEffi) => {
    queryClient.setQueryData(key, data)
    void queryClient.invalidateQueries({ queryKey: ['order', order.id, 'history'] })
  }

  const add = useMutation({
    mutationFn: () => effiApi.addLine(order.id, { effiArticleId: article!.id, quantity: parseAmount(qty) ?? 1, unitPrice: parseAmount(price), isLabor }),
    onSuccess: (data) => {
      setData(data)
      toast.success(isLabor ? 'Mano de obra agregada a la orden' : 'Repuesto agregado a la orden')
      setArticle(null)
      setQty('1')
      setPrice('')
      setIsLabor(false)
    },
    onError: (err) => toast.error('No se pudo agregar', { description: errorMessage(err) }),
  })

  const remove = useMutation({
    mutationFn: (lineId: string) => effiApi.removeLine(order.id, lineId),
    onSuccess: setData,
    onError: (err) => toast.error('No se pudo quitar', { description: errorMessage(err) }),
  })

  const remission = useMutation({
    mutationFn: () => effiApi.createRemission(order.id),
    onSuccess: (data) => {
      setData(data)
      if (data.remission?.status === 'Created') toast.success('Remisión creada en Effi')
      else toast.error('Effi no creó la remisión', { description: data.remission?.lastError ?? undefined })
    },
    onError: (err) => toast.error('No se pudo crear la remisión', { description: errorMessage(err) }),
  })

  if (effi.isLoading) return <Loading />
  if (effi.isError) return <Alert tone="rose">{errorMessage(effi.error)}</Alert>
  const data = effi.data!

  if (!data.enabled) {
    return (
      <Alert tone="amber" title="Effi no está activo para esta sede">
        Los repuestos salen del inventario de Effi. Un administrador debe configurar la API key en el servidor y la sucursal y bodega de Effi en Configuración → Effi.
      </Alert>
    )
  }

  const canEdit = can('orders.work') && !data.locked
  const qtyNumber = parseAmount(qty) ?? 0
  const lowStock = article && article.managesStock && (article.stockHere ?? 0) < qtyNumber

  return (
    <div className="space-y-4">
      <RemissionCard order={order} data={data} onRetry={() => remission.mutate()} retrying={remission.isPending} onLinked={() => void effi.refetch()} />

      {canEdit ? (
        <Card title="Agregar repuesto o mano de obra desde Effi">
          <div className="space-y-3">
            {article ? (
              <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-slate-50 p-3 text-sm">
                <span>
                  <strong>{article.description}</strong> {article.reference ? <span className="text-slate-500">({article.reference})</span> : null}
                  <span className="ml-2 text-slate-500">{stockLabel(article)}</span>
                </span>
                <Button size="sm" variant="ghost" onClick={() => setArticle(null)}>
                  Cambiar
                </Button>
              </div>
            ) : (
              <EffiArticlePicker
                onSelect={(a) => {
                  setArticle(a)
                  setPrice(a.suggestedPrice !== null ? String(a.suggestedPrice).replace('.', ',') : '')
                  setIsLabor(!a.managesStock && /mano de obra|servicio/i.test(a.description))
                }}
              />
            )}
            {article ? (
              <>
                {lowStock ? (
                  <Alert tone="amber">
                    No hay existencias suficientes en la bodega de esta sede. Puede agregarlo igual (por ejemplo, si está pedido), pero Effi rechazará la remisión hasta que haya stock.
                  </Alert>
                ) : null}
                <div className="grid gap-3 sm:grid-cols-3">
                  <Field label="Cantidad">
                    <Input inputMode="decimal" value={qty} onChange={(e) => setQty(e.target.value)} />
                  </Field>
                  <Field label="Precio unitario sin IVA (COP)" hint="Sugerido según la tarifa de Effi.">
                    <Input inputMode="decimal" value={price} onChange={(e) => setPrice(e.target.value)} />
                  </Field>
                  <div className="flex items-end pb-2">
                    <Checkbox label="Es mano de obra" checked={isLabor} onChange={(e) => setIsLabor(e.target.checked)} />
                  </div>
                </div>
                <div className="flex justify-end">
                  <Button variant="primary" loading={add.isPending} disabled={qtyNumber <= 0} onClick={() => add.mutate()}>
                    Agregar a la orden
                  </Button>
                </div>
              </>
            ) : null}
          </div>
        </Card>
      ) : null}

      <Card title="Repuestos y mano de obra de la orden" padded={false}>
        {data.lines.length === 0 ? (
          <div className="p-4">
            <EmptyState title="Todavía no hay repuestos" description="Busque el repuesto en Effi y agréguelo. Al terminar la reparación se crea la remisión de venta con estos ítems." />
          </div>
        ) : (
          <Table>
            <thead className="bg-slate-50">
              <tr>
                <Th>Ítem</Th>
                <Th align="right">Cant.</Th>
                <Th align="right">Precio</Th>
                <Th align="right">Subtotal</Th>
                <Th>Agregado</Th>
                {canEdit ? <Th /> : null}
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {data.lines.map((l) => (
                <tr key={l.id}>
                  <Td>
                    {l.description} {l.reference ? <span className="text-xs text-slate-500">{l.reference}</span> : null}{' '}
                    {l.isLabor ? <Badge tone="indigo">Mano de obra</Badge> : null}
                  </Td>
                  <Td align="right">{formatQty(l.quantity)}</Td>
                  <Td align="right">{money(l.unitPrice, 'COP')}</Td>
                  <Td align="right">{money(l.subtotal, 'COP')}</Td>
                  <Td className="text-slate-500">{dateTime(l.createdAtUtc)}</Td>
                  {canEdit ? (
                    <Td align="right">
                      <Button size="sm" variant="ghost" aria-label="Quitar" loading={remove.isPending && remove.variables === l.id} onClick={() => remove.mutate(l.id)}>
                        ✕
                      </Button>
                    </Td>
                  ) : null}
                </tr>
              ))}
              <tr className="bg-slate-50 font-medium">
                <Td colSpan={3}>Subtotal sin impuestos</Td>
                <Td align="right">{money(data.linesSubtotal, 'COP')}</Td>
                <Td colSpan={canEdit ? 2 : 1} />
              </tr>
            </tbody>
          </Table>
        )}
      </Card>
    </div>
  )
}

function RemissionCard({ order, data, onRetry, retrying, onLinked }: { order: RepairOrder; data: OrderEffi; onRetry: () => void; retrying: boolean; onLinked: () => void }) {
  const { can } = useSession()
  const r = data.remission
  const finished = order.status === 'Ready' || order.status === 'Delivered'

  if (r?.status === 'Created') {
    return (
      <Alert tone="green" title="Remisión de venta creada en Effi">
        Remisión {r.effiRemissionId ?? ''} en la sucursal {r.effiSucursal ?? ''} de Effi{r.total !== null ? `, total ${money(r.total, 'COP')}` : ''}. Los repuestos quedaron descontados de la bodega y ya no se pueden modificar.
      </Alert>
    )
  }

  return (
    <Card title="Remisión en Effi">
      <div className="space-y-3 text-sm">
        {r?.status === 'Failed' ? (
          <Alert tone="rose" title="Effi no creó la remisión">
            {r.lastError}
          </Alert>
        ) : (
          <p className="text-slate-600">La remisión de venta se crea automáticamente en Effi cuando la orden pasa a «Listo para entregar».</p>
        )}
        {data.customerEffiCode === null ? <CustomerLink order={order} onLinked={onLinked} /> : <p className="text-slate-600">Cliente vinculado a Effi (código {data.customerEffiCode}).</p>}
        {can('orders.manage') && (finished || r?.status === 'Failed') ? (
          <div className="flex justify-end">
            <Button variant="primary" loading={retrying} disabled={data.lines.length === 0} onClick={onRetry}>
              {r ? 'Reintentar remisión' : 'Crear remisión ahora'}
            </Button>
          </div>
        ) : null}
      </div>
    </Card>
  )
}

function CustomerLink({ order, onLinked }: { order: RepairOrder; onLinked: () => void }) {
  const [q, setQ] = useState('')
  const debounced = useDebounced(q.trim(), 400)
  const search = useQuery({ queryKey: ['effi', 'customers', debounced], queryFn: () => effiApi.customers(debounced), enabled: debounced.length >= 3, retry: false })
  const link = useMutation({
    mutationFn: (c: EffiCustomer) => effiApi.linkCustomer(order.customerId, c.code),
    onSuccess: () => {
      toast.success('Cliente vinculado a Effi')
      onLinked()
    },
    onError: (err) => toast.error('No se pudo vincular', { description: errorMessage(err) }),
  })

  return (
    <div className="space-y-2 rounded-lg border border-slate-200 p-3">
      <p className="text-slate-600">
        El cliente aún no está vinculado a Effi. Se buscará automáticamente por documento o celular; si no aparece, búsquelo aquí (o créelo primero en Effi).
      </p>
      <Input placeholder="Cédula/NIT, celular o nombre en Effi…" value={q} onChange={(e) => setQ(e.target.value)} aria-label="Buscar cliente en Effi" />
      {search.isError ? <p className="text-red-700">{errorMessage(search.error)}</p> : null}
      {(search.data ?? []).length > 0 ? (
        <ul className="divide-y divide-slate-100 rounded border border-slate-100">
          {search.data!.map((c) => (
            <li key={c.code} className="flex items-center justify-between gap-2 px-3 py-2">
              <span>
                <strong>{c.name}</strong> <span className="text-slate-500">{[c.idNumber, c.phone].filter(Boolean).join(' · ')}</span>
              </span>
              <Button size="sm" loading={link.isPending && link.variables?.code === c.code} onClick={() => link.mutate(c)}>
                Vincular
              </Button>
            </li>
          ))}
        </ul>
      ) : debounced.length >= 3 && search.isSuccess ? (
        <p className="text-slate-500">Sin resultados en Effi.</p>
      ) : null}
    </div>
  )
}
