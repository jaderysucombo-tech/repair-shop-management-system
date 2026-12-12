# Integración con Effi ERP

Effi es la única fuente de inventario, clientes y facturación. La plataforma no lleva stock propio: los repuestos se consultan en Effi y, al terminar la reparación, se crea en Effi la remisión de venta.

## Configuración

1. **Servidor.** Defina `EFFI_API_KEY` (y, si cambia, `EFFI_BASE_URL`, por defecto `https://effi.com.co/api/`) en `deploy/.env`. En desarrollo: `Integrations__Effi__ApiKey` y `Integrations__Effi__BaseUrl`.
2. **Cada sede.** En *Configuración → Effi e integraciones* un administrador indica los ids de Effi de esa sede:
   - sucursal y bodega de donde salen los repuestos;
   - centro de costos y forma de pago de la remisión (a crédito, el saldo se cobra en Effi; de contado, Effi exige además medio de pago y caja);
   - opcionales: tarifa de precios para sugerir precios, vendedor, artículo de mano de obra;
   - en qué estado se crea la remisión: *Listo para entregar* (por defecto) o *Entregado*.

## Flujo

1. En la orden, pestaña **Repuestos**, el técnico busca en Effi por referencia, código de barras o nombre. Se ve el stock de la bodega de su sede y de las demás sedes.
2. Al agregar un repuesto se guardan el artículo, la descripción, los impuestos de Effi y el precio (sugerido por la tarifa, editable).
3. Cuando la orden pasa al estado configurado, se crea la remisión (`POST api/remision_v`) con esos ítems. La llave de idempotencia es fija por orden (`ro-<id>`), así que un reintento nunca duplica la remisión.
4. El cliente se vincula a su tercero de Effi automáticamente por documento o celular; si no hay una coincidencia única, se vincula a mano desde la misma pestaña.
5. Si Effi rechaza la remisión (sin stock, cliente inexistente, etc.), el error queda visible en la orden y se puede **reintentar**. El cambio de estado nunca se bloquea por Effi.
6. Creada la remisión, los repuestos de la orden quedan bloqueados.

## Pendiente de validar con la cuenta real

- La forma exacta de la respuesta de `POST api/remision_v` (se toma el `id` y `total_transaccion` de forma tolerante).
- El redondeo del total (subtotal + impuestos) frente al cálculo de Effi en `valor_forma_pago`.
