import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { ordersApi } from '../../../api/endpoints'
import { errorMessage, newIdempotencyKey } from '../../../api/http'
import type { OrderPayment, PaymentMethod, RepairOrder } from '../../../api/types'
import { useSession } from '../../../auth/session'
import { Money } from '../../../components/domain'
import { Alert, Badge, Button, Card, EmptyState, Field, Input, KeyValue, Loading, Modal, Select, Table, Td, Th } from '../../../components/ui'
import { dateTime, money, parseAmount } from '../../../lib/format'
import { openPdf } from '../../../lib/files'
import { PAYMENT_METHOD } from '../../../lib/labels'

export function PaymentsPanel({ order }: { order: RepairOrder }) {
  const { can } = useSession()
  const queryClient = useQueryClient()
  const financials = useQuery({ queryKey: ['order', order.id, 'financials'], queryFn: () => ordersApi.financials(order.id) })
  const payments = useQuery({ queryKey: ['order', order.id, 'payments'], queryFn: () => ordersApi.payments(order.id) })
  const [paying, setPaying] = useState(false)
  const [refunding, setRefunding] = useState<OrderPayment | null>(null)
  const [agreed, setAgreed] = useState(false)

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['order', order.id] })
    void queryClient.invalidateQueries({ queryKey: ['orders'] })
  }

  const f = financials.data
  const cancelled = order.status === 'Cancelled'

  return (
    <div className="space-y-4">
      <Card
        title="Resumen"
        actions={
          can('orders.work') && !order.isWarrantyClaim && order.status !== 'Delivered' && !cancelled ? (
            <Button size="sm" variant="ghost" onClick={() => setAgreed(true)}>
              {f?.hasAgreedPrice ? 'Cambiar precio acordado' : 'Fijar precio sin presupuesto detallado'}
            </Button>
          ) : null
        }
      >
        {financials.isLoading || !f ? (
          <Loading />
        ) : (
          <div className="space-y-3">
            <KeyValue
              items={[
                { label: 'Precio acordado', value: f.hasAgreedPrice ? money(f.agreedPrice, f.currency) : <span className="text-slate-400">Sin presupuesto aprobado</span> },
                { label: 'Repuestos extra', value: money(f.extraCharges, f.currency), hidden: f.extraCharges === 0 },
                { label: 'Total', value: <strong>{money(f.total, f.currency)}</strong> },
                { label: 'Pagado', value: money(f.paid, f.currency) },
                { label: 'Saldo', value: <Money value={f.balanceDue} currency={f.currency} colorize className="font-semibold" /> },
              ]}
            />
            {can('sales') && !cancelled ? (
              <div className="flex flex-wrap gap-2">
                <Button variant="primary" onClick={() => setPaying(true)}>
                  Registrar pago / abono
                </Button>
              </div>
            ) : null}
          </div>
        )}
      </Card>

      <Card title="Movimientos" padded={false}>
        {payments.isLoading ? (
          <Loading />
        ) : (payments.data ?? []).length === 0 ? (
          <div className="p-4">
            <EmptyState title="Sin pagos registrados" />
          </div>
        ) : (
          <Table>
            <thead className="bg-slate-50">
              <tr>
                <Th>Fecha</Th>
                <Th>Tipo</Th>
                <Th>Medio</Th>
                <Th>Referencia</Th>
                <Th align="right">Monto</Th>
                <Th />
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {payments.data!.map((p) => (
                <tr key={p.id}>
                  <Td className="whitespace-nowrap text-slate-600">{dateTime(p.createdAtUtc)}</Td>
                  <Td>{p.type === 'Refund' ? <Badge tone="rose">Devolución</Badge> : p.isDeposit ? <Badge tone="indigo">Abono</Badge> : <Badge tone="green">Pago</Badge>}</Td>
                  <Td>{PAYMENT_METHOD[p.method]}</Td>
                  <Td className="text-slate-500">{p.reference ?? '—'}</Td>
                  <Td align="right" className={p.type === 'Refund' ? 'text-rose-700' : undefined}>
                    {p.type === 'Refund' ? '-' : ''}
                    {money(p.amount, p.currency)}
                    {p.refundedAmount > 0 ? <span className="block text-xs text-slate-500">devuelto {money(p.refundedAmount, p.currency)}</span> : null}
                  </Td>
                  <Td align="right" className="whitespace-nowrap">
                    {p.type === 'Payment' ? (
                      <>
                        <Button size="sm" variant="ghost" onClick={() => void openPdf(`/orders/${order.id}/documents/payments/${p.id}`)}>
                          Recibo
                        </Button>
                        {can('sales') && p.refundedAmount < p.amount ? (
                          <Button size="sm" variant="ghost" onClick={() => setRefunding(p)}>
                            Devolver
                          </Button>
                        ) : null}
                      </>
                    ) : null}
                  </Td>
                </tr>
              ))}
            </tbody>
          </Table>
        )}
      </Card>

      {paying && f ? <PaymentDialog order={order} balance={f.balanceDue} currency={f.currency} onClose={() => setPaying(false)} onDone={() => { setPaying(false); refresh() }} /> : null}
      {refunding ? <RefundDialog order={order} payment={refunding} onClose={() => setRefunding(null)} onDone={() => { setRefunding(null); refresh() }} /> : null}
      {agreed && f ? <AgreedPriceDialog order={order} current={f.hasAgreedPrice ? f.agreedPrice : null} currency={f.currency} onClose={() => setAgreed(false)} onDone={() => { setAgreed(false); refresh() }} /> : null}
    </div>
  )
}

function PaymentDialog({ order, balance, currency, onClose, onDone }: { order: RepairOrder; balance: number; currency: string; onClose: () => void; onDone: () => void }) {
  const [amount, setAmount] = useState(balance > 0 ? String(balance).replace('.', ',') : '')
  const [method, setMethod] = useState<PaymentMethod>('Cash')
  const [reference, setReference] = useState('')
  const [key] = useState(newIdempotencyKey())
  const value = parseAmount(amount) ?? 0
  const pay = useMutation({
    mutationFn: () => ordersApi.addPayment(order.id, { amount: value, currency, method, reference: reference.trim() || null }, key),
    onSuccess: () => {
      toast.success('Pago registrado')
      onDone()
    },
    onError: (err) => toast.error('No se pudo registrar el pago', { description: errorMessage(err) }),
  })
  return (
    <Modal
      open
      size="sm"
      onClose={onClose}
      title="Registrar pago"
      description={balance > 0 ? `Saldo: ${money(balance, currency)}` : 'La orden no tiene saldo pendiente: se registra como abono.'}
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" loading={pay.isPending} disabled={value <= 0} onClick={() => pay.mutate()}>
            Registrar {value > 0 ? money(value, currency) : ''}
          </Button>
        </>
      }
    >
      <div className="space-y-3">
        <Field label={`Monto (${currency})`}>
          <Input inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} autoFocus />
        </Field>
        <Field label="Medio de pago">
          <Select value={method} onChange={(e) => setMethod(e.target.value as PaymentMethod)}>
            {(Object.keys(PAYMENT_METHOD) as PaymentMethod[]).map((m) => (
              <option key={m} value={m}>
                {PAYMENT_METHOD[m]}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Referencia" hint="N° de transferencia, últimos 4 de la tarjeta…">
          <Input value={reference} onChange={(e) => setReference(e.target.value)} />
        </Field>
        {balance > 0 && value > balance ? <Alert tone="rose">El monto supera el saldo pendiente.</Alert> : null}
      </div>
    </Modal>
  )
}

function RefundDialog({ order, payment, onClose, onDone }: { order: RepairOrder; payment: OrderPayment; onClose: () => void; onDone: () => void }) {
  const max = payment.amount - payment.refundedAmount
  const [amount, setAmount] = useState(String(max).replace('.', ','))
  const [method, setMethod] = useState<PaymentMethod>(payment.method)
  const [reason, setReason] = useState('')
  const value = parseAmount(amount) ?? 0
  const refund = useMutation({
    mutationFn: () => ordersApi.refundPayment(order.id, payment.id, { amount: value, method, reason: reason.trim() }),
    onSuccess: () => {
      toast.success('Devolución registrada')
      onDone()
    },
    onError: (err) => toast.error('No se pudo devolver', { description: errorMessage(err) }),
  })
  return (
    <Modal
      open
      size="sm"
      onClose={onClose}
      title="Devolver pago"
      description={`Pago de ${money(payment.amount, payment.currency)} (${PAYMENT_METHOD[payment.method]})`}
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="danger" loading={refund.isPending} disabled={value <= 0 || value > max || reason.trim().length < 3} onClick={() => refund.mutate()}>
            Devolver
          </Button>
        </>
      }
    >
      <div className="space-y-3">
        <Field label="Monto">
          <Input inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} />
        </Field>
        <Field label="Se devuelve en">
          <Select value={method} onChange={(e) => setMethod(e.target.value as PaymentMethod)}>
            {(Object.keys(PAYMENT_METHOD) as PaymentMethod[]).map((m) => (
              <option key={m} value={m}>
                {PAYMENT_METHOD[m]}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Motivo" required>
          <Input value={reason} onChange={(e) => setReason(e.target.value)} />
        </Field>
      </div>
    </Modal>
  )
}

function AgreedPriceDialog({ order, current, currency, onClose, onDone }: { order: RepairOrder; current: number | null; currency: string; onClose: () => void; onDone: () => void }) {
  const [amount, setAmount] = useState(current !== null ? String(current).replace('.', ',') : '')
  const [cur, setCur] = useState(currency)
  const save = useMutation({
    mutationFn: () => ordersApi.setAgreedPrice(order.id, amount.trim() ? parseAmount(amount) : null, cur),
    onSuccess: () => {
      toast.success('Precio acordado actualizado')
      onDone()
    },
    onError: (err) => toast.error(errorMessage(err)),
  })
  return (
    <Modal
      open
      size="sm"
      onClose={onClose}
      title="Precio acordado"
      description="Para reparaciones simples sin presupuesto detallado. Cuenta como aprobado por el cliente."
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" loading={save.isPending} onClick={() => save.mutate()}>
            Guardar
          </Button>
        </>
      }
    >
      <div className="grid grid-cols-3 gap-3">
        <Field label="Monto" className="col-span-2" hint="Vacío para quitarlo">
          <Input inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} autoFocus />
        </Field>
        <Field label="Moneda">
          <Select value={cur} onChange={(e) => setCur(e.target.value)}>
            <option value="COP">COP</option>
            <option value="USD">USD</option>
          </Select>
        </Field>
      </div>
    </Modal>
  )
}
