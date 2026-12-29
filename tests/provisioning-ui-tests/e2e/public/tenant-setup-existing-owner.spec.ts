import { test, expect, type Page } from '@playwright/test';

// The mocked API answers this code with ownerHasAccount = true.
const existingOwnerCode = 'existing-owner-code';

const form = (page: Page) => page.getByRole('form', { name: 'Existing owner setup form' });

async function submitPassword(page: Page, password: string) {
  await page.goto(`/provisioning?code=${existingOwnerCode}`);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Create tenant' }).click();
}

test('owner with an account is asked only for the password', async ({ page }) => {
  await page.goto(`/provisioning?code=${existingOwnerCode}`);

  await expect(form(page)).toBeVisible();
  await expect(page.getByText('You already have an account with this email. Enter its password to set up the new tenant.')).toBeVisible();

  await expect(page.getByLabel('Tenant Name')).toHaveValue('Mock Tenant');
  await expect(page.getByLabel('Slug')).toHaveValue('mock-tenant');
  await expect(page.getByLabel('Email')).toHaveValue('mockowner@contoso.test');
  await expect(page.getByLabel('Account Role')).toHaveValue('Admin');
  for (const label of ['Tenant Name', 'Slug', 'Email', 'Account Role']) {
    await expect(page.getByLabel(label)).not.toBeEditable();
  }

  await expect(page.getByLabel('Password')).toBeEditable();
  await expect(form(page).locator('input:not([readonly])')).toHaveCount(1);
});

test('correct password shows the completed tenant', async ({ page }) => {
  await submitPassword(page, 'current-password');

  await expect(page).toHaveURL(/\/provisioning\/complete$/);
  await expect(page.getByText('Your tenant is ready', { exact: true })).toBeVisible();
  await expect(page.getByText('Tenant Name').locator('..').getByText('Mock Tenant')).toBeVisible();
  await expect(page.getByText('Slug').locator('..').getByText('mock-tenant')).toBeVisible();
  await expect(page.getByText('Username').locator('..').getByText('existing.owner')).toBeVisible();
  await expect(page.getByText('Role').locator('..').getByText('Admin')).toBeVisible();
});

test('wrong password is shown on the password field', async ({ page }) => {
  await submitPassword(page, 'wrong-password');

  await expect(page.getByLabel('Password')).toHaveAccessibleDescription(
    'We could not verify your account with this password.');
  await expect(form(page)).toBeVisible();
  await expect(page.getByRole('button', { name: 'Create tenant' })).toBeEnabled();
});

test('too many attempts asks the owner to wait', async ({ page }) => {
  await submitPassword(page, 'too-many-attempts');

  await expect(page.getByRole('alert')).toHaveText('Too many attempts. Please wait a minute and try again.');
  await expect(form(page)).toBeVisible();
});
