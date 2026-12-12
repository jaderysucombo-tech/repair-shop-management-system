import { expect, test } from '@playwright/test'
import { createOrderViaUi, login, moveOrderTo } from './helpers'

test('admin: settings, invitations and templates', async ({ page }) => {
  test.setTimeout(120_000)
  const ts = Date.now()
  await login(page, 'admin')

  await page.goto('/settings?tab=operation')
  await page.getByLabel('Garantía por defecto (días)').fill('120')
  await page.getByRole('button', { name: 'Guardar cambios' }).click()
  await expect(page.getByText('Configuración guardada')).toBeVisible()

  await page.goto('/settings?tab=users')
  await page.getByRole('button', { name: '+ Invitar usuario' }).click()
  await page.getByRole('dialog').getByLabel('Nombre').fill('Técnica E2E')
  await page.getByRole('dialog').getByLabel('Email').fill(`tecnica.${ts}@example.com`)
  await page.getByRole('button', { name: 'Crear invitación' }).click()
  await expect(page.getByLabel('Link')).toHaveValue(/\/invitacion\?token=/)
  await page.getByRole('button', { name: 'Listo' }).click()

  await page.goto('/settings?tab=templates')
  await page.getByRole('button', { name: /Listo para entregar/ }).first().click()
  const editor = page.getByRole('dialog')
  await editor.getByRole('button', { name: 'customer_first_name', exact: true }).click()
  await expect(editor.getByRole('textbox', { name: 'Texto' })).toHaveValue(/\{\{customer_first_name\}\}/)
  await editor.getByRole('button', { name: 'Guardar', exact: true }).click()
  await expect(page.getByText('Plantilla guardada')).toBeVisible()
})

test('the customer approves the quote from the portal', async ({ page, browser }) => {
  test.setTimeout(120_000)
  await login(page, 'admin')
  await createOrderViaUi(page, 'La batería dura muy poco')
  await moveOrderTo(page, 'En diagnóstico')

  await page.getByRole('tab', { name: /^Presupuestos/ }).click()
  await page.getByRole('button', { name: '+ Armar presupuesto' }).click()
  await page.getByLabel('Precio unit.').first().fill('18000')
  await page.getByRole('button', { name: 'Guardar borrador' }).click()
  await page.getByRole('button', { name: 'Enviar al cliente' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Enviar', exact: true }).click()
  await page.getByRole('button', { name: 'Listo' }).click()
  const trackingUrl = await page.getByRole('link', { name: 'abrir' }).getAttribute('href')

  const anonymous = await browser.newContext()
  const portal = await anonymous.newPage()
  await portal.goto(new URL(trackingUrl!).pathname)
  await expect(portal.getByText('La batería dura muy poco')).toBeVisible()
  await portal.getByRole('button', { name: 'Aprobar' }).click()
  await portal.getByRole('button', { name: 'Sí, aprobar' }).click()
  await expect(portal.getByText('Aprobado', { exact: true })).toBeVisible()
  await anonymous.close()

  await page.reload()
  await page.getByRole('tab', { name: /^Presupuestos/ }).click()
  await expect(page.getByText('Aprobado', { exact: true }).first()).toBeVisible()
})
