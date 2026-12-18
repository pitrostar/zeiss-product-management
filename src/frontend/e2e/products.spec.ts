import { expect, test, type Page } from '@playwright/test';
import { parse } from 'lossless-json';

const products = '/api/products';
test.beforeEach(async ({ page, request }) => {
  const probe = await request.get(products + '/100000', { maxRedirects: 0, timeout: 10000 });
  expect(probe.status()).toBe(200);
  expect((await probe.json()).name).toBe(process.env['E2E_MARKER']);
  await page.goto('/products');
  await expect(
    page.getByRole('button', { name: process.env['E2E_MARKER'], exact: true }),
  ).toBeVisible();
});

test('inventory metrics stay global across inclusive and combined filters', async ({ page }) => {
  const names = page.locator('tbody th button');
  const totals = page.locator('dd');
  await expect(names).toHaveCount(8);
  await expect(totals).toHaveText(['8', '315', '1', '1']);
  const search = page.getByRole('searchbox', { name: 'Search by name' });
  await search.fill('pTiCa');
  await expect(names).toHaveText(['Optical Calibration Kit', 'Optical Cleaning Kit']);
  await page.getByLabel('Min stock').fill('8');
  await page.getByLabel('Max stock').fill('12');
  await expect(names).toHaveText(['Optical Calibration Kit']);
  await search.clear();
  await expect(names).toHaveText(['Industrial Microscope', 'Optical Calibration Kit']);
  await expect(totals).toHaveText(['8', '315', '1', '1']);
});

async function action(page: Page, name: string, operation: string) {
  await page.getByRole('button', { name: 'Actions for ' + name + ' #' }).click();
  await page.getByRole('menuitem', { name: operation }).click();
  await expect(page.getByRole('dialog', { name: operation })).toBeVisible();
}

test('create, reconcile a competing edit, reload exact cents and confirm deletion', async ({
  page,
  request,
}) => {
  const name = 'E2E objective';
  const dialog = page.getByRole('dialog');
  const button = (name: string) => dialog.getByRole('button', { name });
  await page.getByRole('button', { name: /New Product/ }).click();
  await dialog.getByLabel('Name').fill(name);
  const price = dialog.getByLabel('Price');
  await price.fill('9999999999999999.99');
  await dialog.getByLabel('Initial stock').fill('3');
  const created = page.waitForResponse(
    (r) => r.url().endsWith(products) && r.request().method() === 'POST',
  );
  await button('Create product').click();
  const response = await created;
  expect(response.status()).toBe(201);
  const { id, version } = await response.json();
  expect(String(id)).toMatch(/^[1-9]\d{5}$/);
  const path = products + '/' + id;
  const read = async () =>
    parse(await (await request.get(path, { failOnStatusCode: true })).text()) as {
      price: object;
      description: string;
      stock: object;
    };
  expect((await read()).price.toString()).toBe('9999999999999999.99');
  await expect(page.getByText('#' + id)).toBeVisible();
  await action(page, name, 'Edit product');
  await expect(price).toHaveValue('9999999999999999.99');
  await price.fill('9007199254740993.01');
  const description = dialog.getByLabel('Description');
  await description.fill('local draft');
  expect(
    (
      await request.put(path, { data: { name, description: 'other editor', price: 12, version } })
    ).status(),
  ).toBe(204);
  const save = button('Save changes');
  await save.click();
  await expect(dialog.getByRole('alert')).toContainText('Another user');
  await button('Reload product').click();
  await expect(dialog).toContainText('other editor');
  await expect(description).toHaveValue('local draft');
  await expect(save).toBeDisabled();
  await dialog.getByRole('checkbox', { name: /reviewed/ }).check();
  await save.click();
  await expect(dialog).toBeHidden();
  await page.reload();
  await page.getByRole('button', { name, exact: true }).click();
  await expect(dialog).toContainText('9007199254740993.01');
  await expect(dialog).toContainText('local draft');
  const saved = await read();
  expect(saved.price.toString()).toBe('9007199254740993.01');
  expect(saved.description).toBe('local draft');
  expect(saved.stock.toString()).toBe('3');
  await button('Close').click();
  await action(page, name, 'Delete product');
  await button('Cancel').click();
  await expect(dialog).toBeHidden();
  expect((await request.get(path)).status()).toBe(200);
  await action(page, name, 'Delete product');
  await button('Delete product').click();
  await expect(dialog).toBeHidden();
  await expect(page.getByText('#' + id)).toHaveCount(0);
  expect((await request.get(path)).status()).toBe(404);
});

test('stock deltas persist and a competing decrement prevents overdraft', async ({
  page,
  request,
}) => {
  const name = 'Inspection Camera';
  const path = products + '/100005';
  const dialog = page.getByRole('dialog');
  const quantity = dialog.getByLabel('Quantity');
  const balance = async () => (await (await request.get(path)).json()).stock;
  for (const [operation, units, total] of [
    ['Add Stock', '3', 8],
    ['Remove Stock', '2', 6],
  ] as const) {
    await action(page, name, operation);
    await quantity.fill(units);
    await dialog.getByRole('button', { name: operation }).click();
    await expect(dialog).toBeHidden();
    expect(await balance()).toBe(total);
  }
  await page.reload();
  await action(page, name, 'Remove Stock');
  await expect(dialog).toContainText('Current stock: 6');
  await quantity.fill('6');
  expect((await request.post(path + '/decrement-stock/1')).status()).toBe(200);
  await dialog.getByRole('button', { name: 'Remove Stock' }).click();
  await expect(dialog.getByRole('alert')).toContainText('Insufficient stock');
  await dialog.getByRole('button', { name: 'Reload product' }).click();
  await expect(dialog).toContainText('Current stock: 5');
  await expect(dialog.getByRole('button', { name: 'Remove Stock' })).toBeDisabled();
  expect(await balance()).toBe(5);
});

test('mobile keyboard focus, validation and cancellation', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 740 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
  const trigger = page.getByRole('button', { name: /New Product/ });
  await trigger.focus();
  await page.keyboard.press('Enter');
  const dialog = page.getByRole('dialog', { name: 'New Product' });
  await expect(dialog.getByRole('heading')).toBeFocused();
  await page.keyboard.press('Tab');
  await expect(dialog.getByLabel('Name')).toBeFocused();
  const price = dialog.getByLabel('Price');
  await price.fill('1.001');
  await dialog.getByRole('button', { name: 'Create product' }).click();
  await expect(price).toHaveAttribute('aria-invalid', 'true');
  await expect(price).toHaveAccessibleDescription(/whole cents/);
  await page.keyboard.press('Escape');
  await expect(trigger).toBeFocused();
  await action(page, 'Inspection Camera', 'Product details');
  await expect(page.getByRole('dialog').getByRole('button', { name: 'Close' })).toBeInViewport();
});
