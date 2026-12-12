import { expect, test } from '@playwright/test'
import { createOrderViaUi, login, moveOrderTo } from './helpers'

// Needs the API pointed at an Effi API (or the local stand-in used in development):
// Integrations__Effi__BaseUrl + Integrations__Effi__ApiKey, and E2E_EFFI=1.
test.skip(!process.env.E2E_EFFI, 'Set E2E_EFFI=1 with the API connected to Effi')

const QA_ITEMS = ['Enciende', 'Pantalla', 'Táctil', 'Cámaras', 'Audio / parlantes', 'Micrófono', 'Botones', 'Carga', 'WiFi / señal / Bluetooth', 'Face ID / huella']

test('parts come from Effi and the remission is created when the repair is finished', async ({ page }) => {
  test.setTimeout(120_000)
  await login(page, 'admin')

  // Map this shop to its Effi branch and warehouse.
  await page.goto('/settings?tab=integrations')
  await page.getByLabel('Usar Effi en esta sede').check()
  await page.getByLabel('Sucursal de Effi').fill('1')
  await page.getByLabel('Bodega de Effi').fill('1')
  await page.getByLabel('Centro de costos').fill('1')
  await page.getByLabel('Forma de pago').fill('6')
  await page.getByRole('button', { name: 'Guardar', exact: true }).click()
  await expect(page.getByText('Configuración de Effi guardada')).toBeVisible()

  await createOrderViaUi(page, 'La licuadora no enciende')
  const orderUrl = page.url()
  await moveOrderTo(page, 'En diagnóstico')

  // Add a part from the Effi catalog with the stock of this shop.
  await page.getByRole('tab', { name: /^Repuestos/ }).click()
  await page.getByPlaceholder(/Buscar repuesto en Effi/).fill('motor')
  await expect(page.getByText('4 en esta sede')).toBeVisible()
  await page.getByRole('button', { name: /Motor licuadora Oster 600W/ }).click()
  await page.getByRole('button', { name: 'Agregar a la orden' }).click()
  await expect(page.getByText('Repuesto agregado a la orden')).toBeVisible()
  await expect(page.getByRole('cell', { name: /Motor licuadora Oster 600W/ })).toBeVisible()

  // Link the customer to their Effi record.
  await page.getByLabel('Buscar cliente en Effi').fill('Cliente Test')
  await page.getByRole('button', { name: 'Vincular' }).click()
  await expect(page.getByText('Cliente vinculado a Effi (código 77).')).toBeVisible()

  // Approve a quote, repair, pass QA and finish.
  await page.getByRole('tab', { name: /^Presupuestos/ }).click()
  await page.getByRole('button', { name: '+ Armar presupuesto' }).click()
  await page.getByLabel('Precio unit.').first().fill('110000')
  await page.getByRole('button', { name: 'Guardar borrador' }).click()
  await page.getByRole('button', { name: 'Aprobado', exact: true }).click()
  await page.getByRole('button', { name: 'Aprobar', exact: true }).click()
  await expect(page.getByText('Aprobado', { exact: true }).first()).toBeVisible()
  await moveOrderTo(page, 'En reparación')
  await page.getByRole('tab', { name: /^Checklists/ }).click()
  for (const item of QA_ITEMS) await page.getByRole('group', { name: item }).getByRole('button', { name: 'OK' }).click()
  await page.getByRole('button', { name: 'Aprobar control' }).click()
  await moveOrderTo(page, 'Listo para entregar')

  await page.goto(orderUrl + '?tab=parts')
  await page.getByRole('tab', { name: /^Repuestos/ }).click()
  await expect(page.getByText('Remisión de venta creada en Effi')).toBeVisible()
  await expect(page.getByPlaceholder(/Buscar repuesto en Effi/)).toHaveCount(0)
  if (process.env.E2E_SCREENSHOTS) await page.screenshot({ path: `${process.env.E2E_SCREENSHOTS}/effi_remission.png`, fullPage: true })
})
