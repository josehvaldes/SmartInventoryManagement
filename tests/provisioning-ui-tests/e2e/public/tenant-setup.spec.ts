
import { test, expect } from '@playwright/test';

const invitationCode = '987654321';

test('accepted invitation shows the tenant setup form', async ({ page }) => {
  await page.goto(`/provisioning?code=${invitationCode}`);

  await expect(page.getByText('Tenant set up', { exact: true })).toBeVisible();
  await expect(page.getByText('Fill in the details to set up your tenant')).toBeVisible();
  await expect(page.getByRole('form', { name: 'Tenant Setup form' })).toBeVisible();

  await expect(page.getByLabel('Tenant Name')).toHaveValue('Mock Tenant');
  await expect(page.getByLabel('Slug')).toHaveValue('mock-tenant');
  await expect(page.getByLabel('Owner Name')).toHaveValue('Mock Owner');
  await expect(page.getByLabel('Email')).toHaveValue('mockowner@contoso.test');
  await expect(page.getByLabel('Account Role')).toHaveValue('Admin');
  await expect(page.getByLabel('Tenant Username')).toHaveValue('');
  await expect(page.getByLabel('Password', { exact: true })).toHaveValue('');
  await expect(page.getByLabel('Confirm Password')).toHaveValue('');

  for (const label of ['Tenant Name', 'Slug', 'Email', 'Account Role']) {
    await expect(page.getByLabel(label)).not.toBeEditable();
  }
});

test('missing invitation code shows an invalid invitation state', async ({ page }) => {
  await page.goto('/provisioning');

  await expect(page.getByText('This invitation is not valid', { exact: true })).toBeVisible();
  await expect(page.getByText('Check that you opened the full link from your invitation email.')).toBeVisible();
});

test('expired invitation shows an expired invitation state', async ({ page }) => {
  await page.goto('/provisioning?code=expired-code');

  await expect(page.getByText('This invitation has expired', { exact: true })).toBeVisible();
  await expect(page.getByText('Please contact us to request a new invitation.')).toBeVisible();
});

test('setup form validates field lengths and password confirmation', async ({ page }) => {
  await page.goto(`/provisioning?code=${invitationCode}`);

  await expect(page.getByText('Tenant set up', { exact: true })).toBeVisible();
  await page.getByLabel('Owner Name').fill('O'.repeat(101));
  await page.getByLabel('Tenant Username').fill('ab');
  await page.getByLabel('Password', { exact: true }).fill('short');
  await page.getByLabel('Confirm Password').fill('different-password');
  await page.getByRole('button', { name: 'Create tenant' }).click();

  await expect(page.getByText('Owner name cannot exceed 100 characters.')).toBeVisible();
  await expect(page.getByText('Username must be between 3 and 100 characters long.')).toBeVisible();
  await expect(page.getByText('Password must be between 12 and 128 characters long.')).toBeVisible();
  await expect(page.getByLabel('Confirm Password')).toHaveAccessibleDescription('Passwords do not match.');
  await expect(page.getByRole('form', { name: 'Tenant Setup form' })).toBeVisible();
});

test('taken username is reported by the setup API', async ({ page }) => {
  await page.goto(`/provisioning?code=${invitationCode}`);

  await expect(page.getByText('Tenant set up', { exact: true })).toBeVisible();
  await page.getByLabel('Tenant Username').fill('taken.user');
  await page.getByLabel('Password', { exact: true }).fill('ValidPassword123');
  await page.getByLabel('Confirm Password').fill('ValidPassword123');
  await page.getByRole('button', { name: 'Create tenant' }).click();

  await expect(page.getByLabel('Tenant Username')).toHaveAccessibleDescription('This username is already taken.');
  await expect(page.getByRole('form', { name: 'Tenant Setup form' })).toBeVisible();
});

test('account created after the page was loaded asks to open the link again', async ({ page }) => {
  await page.goto('/provisioning?code=existing-email-code');

  await page.getByLabel('Tenant Username').fill('new.admin');
  await page.getByLabel('Password', { exact: true }).fill('ValidPassword123');
  await page.getByLabel('Confirm Password').fill('ValidPassword123');
  await page.getByRole('button', { name: 'Create tenant' }).click();

  await expect(page.getByLabel('Email')).toHaveAccessibleDescription(
    'The account for this email has changed since this page was opened. Please open the invitation link again.');
  await expect(page.getByRole('form', { name: 'Tenant Setup form' })).toBeVisible();
});

test('validation error from the setup API is shown on its field', async ({ page }) => {
  await page.goto(`/provisioning?code=${invitationCode}`);

  await page.getByLabel('Tenant Username').fill('rejected.user');
  await page.getByLabel('Password', { exact: true }).fill('ValidPassword123');
  await page.getByLabel('Confirm Password').fill('ValidPassword123');
  await page.getByRole('button', { name: 'Create tenant' }).click();

  await expect(page.getByLabel('Tenant Username')).toHaveAccessibleDescription('This username is not allowed.');
  await expect(page.getByRole('form', { name: 'Tenant Setup form' })).toBeVisible();
});

test('completed invitation shows that the tenant is already set up', async ({ page }) => {
  await page.goto('/provisioning?code=completed-code');

  await expect(page.getByText('This tenant is already set up', { exact: true })).toBeVisible();
  await expect(page.getByRole('form', { name: 'Tenant Setup form' })).toHaveCount(0);
});

test('successful setup navigates to the completed route with tenant details', async ({ page }) => {
  await page.goto(`/provisioning?code=${invitationCode}`);

  await expect(page.getByText('Tenant set up', { exact: true })).toBeVisible();
  await page.getByLabel('Tenant Username').fill('new.admin');
  await page.getByLabel('Password', { exact: true }).fill('ValidPassword123');
  await page.getByLabel('Confirm Password').fill('ValidPassword123');
  await page.getByRole('button', { name: 'Create tenant' }).click();

  await expect(page).toHaveURL(/\/provisioning\/complete$/);
  await expect(page.getByText('Your tenant is ready', { exact: true })).toBeVisible();
  await expect(page.getByText('Use this slug and username to sign in to Smart Inventory.')).toBeVisible();
  await expect(page.getByText('Tenant Name').locator('..').getByText('Mock Tenant')).toBeVisible();
  await expect(page.getByText('Slug').locator('..').getByText('mock-tenant')).toBeVisible();
  await expect(page.getByText('Username').locator('..').getByText('new.admin')).toBeVisible();
  await expect(page.getByText('Email').locator('..').getByText('mockowner@contoso.test')).toBeVisible();
  await expect(page.getByText('Role').locator('..').getByText('Admin')).toBeVisible();

  // The data is in the router state, so it survives a reload.
  await page.reload();
  await expect(page.getByText('Your tenant is ready', { exact: true })).toBeVisible();
  await expect(page.getByText('Username').locator('..').getByText('new.admin')).toBeVisible();
});

test('complete route redirects to home when opened directly', async ({ page }) => {
  await page.goto('/provisioning/complete');

  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByRole('heading', { name: /Welcome to Smart Provisioning Management System/i })).toBeVisible();
});