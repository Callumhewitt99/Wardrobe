import { expect, signIn, test } from './fixture';

test('T01, T18: keyboard sign-in, responsive navigation and sign-out', async ({ page, host }) => {
  await signIn(page, host, '/wardrobe');
  await expect(page.getByRole('heading', { name: /Your wardrobe/ })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Fixture Top 001' })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
    await page.evaluate(() => window.innerWidth),
  );
  await page.getByRole('button', { name: 'Sign out' }).press('Enter');
  await expect(page.getByLabel('Owner password')).toBeVisible();
  await page.goto(new URL('/wardrobe', host.origin).href);
  await expect(page.getByRole('heading', { name: 'Open your wardrobe' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Fixture Top 001' })).toHaveCount(0);
});

test('T02, T06: upload a synthetic garment and approve it manually', async ({ page, host }) => {
  await signIn(page, host, '/wardrobe/add');
  await page.getByLabel('Choose photos').setInputFiles({
    name: 'synthetic-top.png',
    mimeType: 'image/png',
    buffer: Buffer.from(host.upload, 'base64'),
  });
  await page.getByLabel(/Garment name/).fill('Browser upload fixture');
  await page.getByRole('button', { name: 'Upload queued garments' }).click();
  await page.getByRole('link', { name: /Review garment/ }).click();
  await expect(page.getByRole('heading', { name: 'Browser upload fixture' })).toBeVisible();
  await page.getByLabel('Category', { exact: true }).selectOption('Top');
  await page.getByRole('button', { name: 'Save & mark ready' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'This piece is ready.' })).toBeVisible();
  await page.getByRole('button', { name: 'Original', exact: true }).click();
  await expect(page.getByRole('img', { name: 'Browser upload fixture' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Thumbnail', exact: true })).toBeEnabled();
});

test('T08, T21: generate, save and log wear for an outfit', async ({ page, host }) => {
  await signIn(page, host, '/stylist');
  await page.getByLabel('Occasion', { exact: true }).fill('Synthetic wardrobe walk');
  await page.getByRole('button', { name: 'Generate outfits', exact: true }).click();
  const footwear = page.getByRole('button', { name: 'Lock Fixture Footwear 003 in Footwear' });
  await footwear.click();
  const regenerated = page.waitForResponse(
    (response) =>
      response.request().method() === 'POST' &&
      response.url().endsWith('/stylist/generate') &&
      response.ok(),
  );
  await page.getByRole('button', { name: 'Regenerate with current locks' }).click();
  await regenerated;
  await expect(footwear).toHaveAttribute('aria-pressed', 'true');
  const saveForm = page.getByRole('group', { name: 'Save this look' });
  await saveForm.getByLabel('Name', { exact: true }).fill('Browser saved outfit');
  await page.getByRole('button', { name: 'Save look', exact: true }).click();
  await page.getByRole('link', { name: /Open saved look to mark worn/ }).click();
  await expect(page.getByRole('heading', { name: 'Browser saved outfit' })).toBeVisible();
  await page.getByLabel('Date worn').fill('2032-03-27');
  await page.getByRole('button', { name: 'Record wear' }).click();
  await expect(
    page.getByRole('status').filter({ hasText: 'Wear recorded for 2032-03-27' }),
  ).toBeVisible();
  await page.reload();
  await expect(page.getByText(/1 of 1 recorded wears/)).toBeVisible();
});

test('T12–T14: generate an itinerary and retain a packed manual extra', async ({ page, host }) => {
  await signIn(page, host, '/trips/new');
  await page.getByLabel('Trip name').fill('Browser weekend');
  await page.getByLabel('Destination').fill('Fixture city');
  await page.getByLabel('Start date').fill('2032-03-27');
  await page.getByLabel('End date').fill('2032-03-29');
  await page.getByRole('button', { name: 'Create trip' }).click();
  await expect(page.getByRole('heading', { name: 'Browser weekend' })).toBeVisible();
  await page.getByRole('button', { name: 'Generate outfits', exact: true }).click();
  await expect(page.getByText(/Plan saved/)).toBeVisible();
  await page.getByRole('button', { name: 'Packing', exact: true }).click();
  await page.getByRole('button', { name: 'Add manual extra' }).click();
  await page.getByLabel('Item name').fill('Fixture adaptor');
  await page.getByLabel('Quantity').fill('2');
  await page.getByRole('button', { name: 'Add to checklist' }).click();

  const manual = page.getByRole('checkbox', { name: /Fixture adaptor/ });
  const settled = page.waitForResponse(
    (response) =>
      response.request().method() === 'PATCH' &&
      response.url().includes('/packing/') &&
      response.ok(),
  );
  await manual.check();
  await settled;
  page.once('dialog', (dialog) => dialog.accept());
  const regenerated = page.waitForResponse(
    (response) =>
      response.request().method() === 'POST' &&
      response.url().endsWith('/generate') &&
      response.ok(),
  );
  await page.getByRole('button', { name: 'Regenerate outfits', exact: true }).click();
  await regenerated;
  await page.reload();
  await page.getByRole('button', { name: 'Packing', exact: true }).click();
  await expect(manual).toBeChecked();
  await expect(page.getByText('× 2', { exact: true })).toBeVisible();
});
