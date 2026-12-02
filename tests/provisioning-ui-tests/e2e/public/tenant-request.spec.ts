import { test, expect } from '@playwright/test';

test('request link is visible', async ({ page }) => {
  await page.goto('/');

  // Expect a title "to contain" a substring.
  await expect(page.getByRole('link', { name: 'Request'  })).toBeVisible();
});

test('admin link is visible', async ({ page }) => {
  await page.goto('/');

  // Click the get started link.
  await expect(page.getByRole('link', { name: 'Login' })).toBeVisible();
});

test('request link navigates to request page', async ({ page }) => {
  await page.goto('/');

  // Click the request link.
  await page.getByRole('link', { name: 'Request' }).click();

  // Expects page to have a heading with the name of Request Tenant.
  await expect(page.getByText('Request a Tenant')).toBeVisible();
  await expect(page.getByRole('form', { name: 'Request Tenant Form' })).toBeVisible();
  await expect(page.getByLabel('Tenant Name')).toBeVisible();
  await expect(page.getByLabel('Slug')).toBeVisible();
  await expect(page.getByLabel('Owner Name')).toBeVisible();
  await expect(page.getByLabel('Owner Email')).toBeVisible();
  await expect(page.getByLabel('Tenant Phone')).toBeVisible();

  await expect(page.getByRole('textbox', { name: 'Tenant Name' })).toHaveValue('');
  await expect(page.getByRole('textbox', { name: 'Slug' })).toHaveValue('');
  await expect(page.getByRole('textbox', { name: 'Owner Name' })).toHaveValue('');
  await expect(page.getByRole('textbox', { name: 'Owner Email' })).toHaveValue('');
  await expect(page.getByRole('textbox', { name: 'Tenant Phone' })).toHaveValue('');

  await expect(page.getByRole('button', { name: 'Request Tenant' })).toBeVisible();
});

