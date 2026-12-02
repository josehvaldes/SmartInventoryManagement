import { test, expect } from '@playwright/test';

test('authenticated user reaches the dashboard without signing in', async ({ page }) => {
  await page.goto('/dashboard');

  await expect(page.getByRole('heading', { name: 'Welcome to the Homepage' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Login with MSAL' })).toHaveCount(0);
});
