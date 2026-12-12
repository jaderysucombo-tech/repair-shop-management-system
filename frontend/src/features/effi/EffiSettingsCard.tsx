import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { effiApi } from '../../api/endpoints'
import { errorMessage } from '../../api/http'
import type { EffiSettings, OrderStatus } from '../../api/types'
import { Alert, Badge, Button, Card, Checkbox, ErrorState, Field, Input, Loading, Select } from '../../components/ui'

const toNum = (v: string): number | null => {
  const n = Number(v.trim())
  return v.trim() === '' || !Number.isFinite(n) || n <= 0 ? null : Math.trunc(n)
}
const toText = (v: number | null | undefined) => (v ? String(v) : '')

/** Maps this shop (sede) to its Effi ERP branch and warehouse, and the defaults used for the sales remission. */
export function EffiSettingsCard() {
  const query = useQuery({ queryKey: ['effi', 'settings'], queryFn: effiApi.settings })
  if (query.isLoading) return <Loading />
  if (query.isError || !query.data) return <ErrorState error={errorMessage(query.error)} onRetry={() => void query.refetch()} />
  return <EffiSettingsForm initial={query.data} />
}

function EffiSettingsForm({ initial }: { initial: EffiSettings }) {
  const queryClient = useQueryClient()
  const [enabled, setEnabled] = useState(initial.enabled)
  const [f, setF] = useState({
    sucursal: toText(initial.sucursal),
    bodega: toText(initial.bodega),
    centroCostos: toText(initial.centroCostos),
    tarifaPrecio: toText(initial.tarifaPrecio),
    formaPago: toText(initial.formaPago),
    medioPago: toText(initial.medioPago),
    cajaSucursal: toText(initial.cajaSucursal),
    cajaId: toText(initial.cajaId),
    vendedor: toText(initial.vendedor),
    articuloManoObra: toText(initial.articuloManoObra),
  })
  const [trigger, setTrigger] = useState<OrderStatus>(initial.remissionTrigger)
  const set = (k: keyof typeof f) => (e: React.ChangeEvent<HTMLInputElement>) => setF((p) => ({ ...p, [k]: e.target.value }))

  const save = useMutation({
    mutationFn: () =>
      effiApi.updateSettings({
        enabled,
        sucursal: toNum(f.sucursal) ?? 0,
        bodega: toNum(f.bodega) ?? 0,
        centroCostos: toNum(f.centroCostos) ?? 0,
        tarifaPrecio: toNum(f.tarifaPrecio),
        formaPago: toNum(f.formaPago) ?? 0,
        medioPago: toNum(f.medioPago),
        cajaSucursal: toNum(f.cajaSucursal),
        cajaId: toNum(f.cajaId),
        vendedor: toNum(f.vendedor),
        articuloManoObra: toNum(f.articuloManoObra),
        remissionTrigger: trigger,
      }),
    onSuccess: (s) => {
      queryClient.setQueryData(['effi', 'settings'], s)
      toast.success('Configuración de Effi guardada')
    },
    onError: (err) => toast.error('No se pudo guardar', { description: errorMessage(err) }),
  })

  return (
    <Card title="Effi ERP · repuestos y remisiones" actions={<Badge tone={initial.enabled && initial.apiConfigured ? 'green' : 'slate'}>{initial.enabled && initial.apiConfigured ? 'Activo' : 'Inactivo'}</Badge>}>
      <div className="space-y-4">
        {!initial.apiConfigured ? (
          <Alert tone="amber" title="Falta la API key de Effi en el servidor">
            Configure la variable EFFI_API_KEY en el servidor. Mientras tanto puede dejar listos los datos de esta sede.
          </Alert>
        ) : null}
        <p className="text-sm text-slate-600">
          Effi es la única fuente de inventario y facturación. Cada sede del taller se asocia a una sucursal y bodega de Effi: de ahí salen los repuestos y ahí se crea la remisión de venta cuando termina la reparación. Los números son los ids de Effi.
        </p>
        <Checkbox checked={enabled} onChange={(e) => setEnabled(e.target.checked)} label="Usar Effi en esta sede" />
        <div className="grid gap-3 sm:grid-cols-3">
          <Field label="Sucursal de Effi" required>
            <Input inputMode="numeric" value={f.sucursal} onChange={set('sucursal')} />
          </Field>
          <Field label="Bodega de Effi" required hint="Bodega de esa sucursal.">
            <Input inputMode="numeric" value={f.bodega} onChange={set('bodega')} />
          </Field>
          <Field label="Centro de costos" required>
            <Input inputMode="numeric" value={f.centroCostos} onChange={set('centroCostos')} />
          </Field>
          <Field label="Forma de pago" required hint="Ej.: 1 = Contado. A crédito, el saldo se cobra en Effi.">
            <Input inputMode="numeric" value={f.formaPago} onChange={set('formaPago')} />
          </Field>
          <Field label="Tarifa de precios" hint="Opcional: tarifa usada para sugerir precios.">
            <Input inputMode="numeric" value={f.tarifaPrecio} onChange={set('tarifaPrecio')} />
          </Field>
          <Field label="Vendedor (código de empleado)" hint="Opcional, si Effi lo exige.">
            <Input inputMode="numeric" value={f.vendedor} onChange={set('vendedor')} />
          </Field>
          <Field label="Medio de pago" hint="Obligatorio en Effi para formas de pago de contado.">
            <Input inputMode="numeric" value={f.medioPago} onChange={set('medioPago')} />
          </Field>
          <Field label="Caja: sucursal">
            <Input inputMode="numeric" value={f.cajaSucursal} onChange={set('cajaSucursal')} />
          </Field>
          <Field label="Caja: id">
            <Input inputMode="numeric" value={f.cajaId} onChange={set('cajaId')} />
          </Field>
          <Field label="Artículo de mano de obra" hint="Id del servicio en Effi (opcional).">
            <Input inputMode="numeric" value={f.articuloManoObra} onChange={set('articuloManoObra')} />
          </Field>
          <Field label="Crear la remisión al pasar a">
            <Select value={trigger} onChange={(e) => setTrigger(e.target.value as OrderStatus)}>
              <option value="Ready">Listo para entregar</option>
              <option value="Delivered">Entregado</option>
            </Select>
          </Field>
        </div>
        <div className="flex justify-end">
          <Button variant="primary" loading={save.isPending} onClick={() => save.mutate()}>
            Guardar
          </Button>
        </div>
      </div>
    </Card>
  )
}
