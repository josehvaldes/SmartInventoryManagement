import { test, expect, type Page } from '@playwright/test';

// Uses the MSW mocks in src/provisioning-ui/src/mocks/handlers.ts:
// three Requested tenant requests (oldest first: Acme Corp, Globex, Initech);
// deciding Globex returns 409, as if another administrator handled it first.

async function openRequests(page: Page) {
  await page.goto('/requests');
  await expect(page.getByRole('heading', { name: 'Requested Tenant Requests' })).toBeVisible();
  await expect(page.getByRole('row', { name: /Acme Corp/ })).toBeVisible();
}

async function decide(page: Page, tenantName: string, action: 'Accept' | 'Reject', reason?: string) {
  await page.getByRole('button', { name: `Review ${tenantName}` }).click();
  if (reason) {
    await page.getByLabel('Reason').fill(reason);
  }
  await page.getByRole('button', { name: action }).click();
}

test('requests menu item opens the requested tenant requests, oldest first', async ({ page }) => {
  await page.goto('/dashboard');
  await page.getByRole('link', { name: 'Requests' }).click();

  await expect(page).toHaveURL(/\/requests$/);
  const rows = page.getByRole('row').filter({ has: page.getByRole('cell') });
  await expect(rows).toHaveCount(3);
  await expect(rows.nth(0)).toContainText('Acme Corp');
  await expect(rows.nth(0)).toContainText('jane@acme.test');
  await expect(rows.nth(1)).toContainText('Globex');
  await expect(rows.nth(2)).toContainText('Initech');
});

test('accepting a request removes it from the list', async ({ page }) => {
  await openRequests(page);

  await decide(page, 'Acme Corp', 'Accept');

  await expect(page.getByRole('status')).toHaveText('Request accepted.');
  await expect(page.getByRole('row', { name: /Acme Corp/ })).toHaveCount(0);
  await expect(page.getByRole('row', { name: /Initech/ })).toBeVisible();
});

test('reject is disabled until a reason is entered', async ({ page }) => {
  await openRequests(page);

  await page.getByRole('button', { name: 'Review Initech' }).click();
  const reject = page.getByRole('button', { name: 'Reject' });
  await expect(reject).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Accept' })).toBeEnabled();

  await page.getByLabel('Reason').fill('   ');
  await expect(reject).toBeDisabled();

  await page.getByLabel('Reason').fill('Duplicate company');
  await expect(reject).toBeEnabled();
});

test('rejecting a request with a reason removes it from the list', async ({ page }) => {
  await openRequests(page);

  await decide(page, 'Initech', 'Reject', 'Duplicate company');

  await expect(page.getByRole('status')).toHaveText('Request rejected.');
  await expect(page.getByRole('row', { name: /Initech/ })).toHaveCount(0);
});

test('a request already handled by another administrator shows a message and leaves the list', async ({ page }) => {
  await openRequests(page);

  await decide(page, 'Globex', 'Accept');

  await expect(page.getByRole('status')).toHaveText('This request was already handled by another administrator.');
  await expect(page.getByRole('row', { name: /Globex/ })).toHaveCount(0);
});

test('shows the empty state when no requests are pending', async ({ page }) => {
  await openRequests(page);

  await decide(page, 'Acme Corp', 'Accept');
  await expect(page.getByRole('row', { name: /Acme Corp/ })).toHaveCount(0);
  await decide(page, 'Globex', 'Accept');
  await expect(page.getByRole('row', { name: /Globex/ })).toHaveCount(0);
  await decide(page, 'Initech', 'Reject', 'Not a real company');

  await expect(page.getByText('No pending requests')).toBeVisible();
  await expect(page.getByRole('table')).toHaveCount(0);
});
