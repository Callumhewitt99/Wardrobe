import { expect, signIn, test } from './fixture';

test('T02, T18: announce a failed photo upload and let the owner replace it', async ({
  page,
  host,
}) => {
  await signIn(page, host, '/wardrobe/add');
  const chooser = page.getByLabel('Choose photos');
  const image = Buffer.from(host.upload, 'base64');
  const submit = page.getByRole('button', { name: 'Upload queued garments' });

  await chooser.setInputFiles({
    name: 'truncated-fixture.png',
    mimeType: 'image/png',
    buffer: image.subarray(0, 24),
  });
  await page.getByLabel(/Garment name/).fill('Broken synthetic garment');
  await submit.press('Enter');

  const entry = page.getByRole('listitem').filter({ hasText: 'truncated-fixture.png' });
  await expect(entry.getByRole('alert')).toContainText('The image could not be decoded');
  await expect(entry.getByRole('status')).toHaveText('Needs attention');
  await expect(entry.getByRole('button', { name: 'Retry same upload' })).toBeEnabled();
  await entry.getByRole('button', { name: 'Remove from queue' }).press('Enter');
  await expect(entry).toHaveCount(0);

  await chooser.setInputFiles({
    name: 'replacement-fixture.png',
    mimeType: 'image/png',
    buffer: image,
  });
  await page.getByLabel(/Garment name/).fill('Replacement synthetic garment');
  await submit.press('Enter');
  await page.getByRole('link', { name: /Review garment/ }).click();
  await expect(page.getByRole('heading', { name: 'Replacement synthetic garment' })).toBeVisible();
});

test('T11, T18: a saved availability change invalidates a look in another tab', async ({
  page,
  host,
}) => {
  await signIn(page, host, '/stylist');
  await page.getByLabel('Occasion', { exact: true }).fill('Synthetic wardrobe walk');
  await page.getByRole('button', { name: 'Generate outfits', exact: true }).click();
  await expect(
    page.getByRole('button', { name: 'Lock Fixture Footwear 003 in Footwear' }),
  ).toBeVisible();
  const name = page
    .getByRole('group', { name: 'Save this look' })
    .getByLabel('Name', { exact: true });
  await name.fill('Pending fixture outfit');

  const other = await page.context().newPage();
  try {
    await other.goto(new URL('/wardrobe', host.origin).href);
    await other.getByRole('link', { name: 'Fixture Footwear 003' }).click();
    await other.getByLabel('Availability', { exact: true }).selectOption('Laundry');
    await other.getByRole('button', { name: 'Save & mark ready' }).click();
    await expect(
      other.getByRole('status').filter({ hasText: 'This piece is ready.' }),
    ).toBeVisible();

    await page.getByRole('button', { name: 'Save look', exact: true }).press('Enter');
    await expect(page.getByRole('alert')).toContainText('regenerate before saving');
    await expect(name).toHaveValue('Pending fixture outfit');
    await expect(page.getByRole('alert').getByRole('link', { name: /Saved looks/ })).toBeVisible();
  } finally {
    await other.close();
  }
});

test('T16, T18: stale preferences preserve the draft until the owner reloads', async ({
  page,
  host,
}) => {
  await signIn(page, host, '/settings');
  const name = page.getByLabel('Display name');
  const submit = page.getByRole('button', { name: 'Save preferences' });
  await expect(name).toHaveValue('Fixture owner');
  await name.fill('Unsaved preferences draft');

  const other = await page.context().newPage();
  try {
    await other.goto(new URL('/settings', host.origin).href);
    const otherName = other.getByLabel('Display name');
    await expect(otherName).toHaveValue('Fixture owner');
    await otherName.fill('Saved fixture owner');
    await other.getByRole('button', { name: 'Save preferences' }).press('Enter');
    await expect(other.getByRole('status').filter({ hasText: 'Preferences saved.' })).toBeVisible();

    await submit.press('Enter');
    const alert = page.getByRole('alert');
    await expect(alert).toContainText('Your edits are still here');
    await expect(name).toHaveValue('Unsaved preferences draft');
    await expect(submit).toBeDisabled();
    page.once('dialog', (dialog) => dialog.accept());
    await alert.getByRole('button', { name: 'Reload saved preferences' }).press('Enter');
    await expect(name).toHaveValue('Saved fixture owner');
    await expect(alert).toHaveCount(0);
  } finally {
    await other.close();
  }
});
