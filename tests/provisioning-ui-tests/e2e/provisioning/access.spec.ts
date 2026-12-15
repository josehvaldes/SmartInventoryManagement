import { test, expect, type Page } from '@playwright/test';

// The whoami mock in src/provisioning-ui/src/mocks/handlers.ts reads the operator's role from this key.
async function signInAs(page: Page, role: string) {
  await page.addInitScript((value) => localStorage.setItem('mock-role', value), role);
}

for (const role of ['PlatformAdmin', 'InvitationApprover']) {
  test(`${role} can open the tenant requests and review them`, async ({ page }) => {
    await signInAs(page, role);
    await page.goto('/dashboard');
    await page.getByRole('link', { name: 'Requests' }).click();

    await expect(page.getByRole('row', { name: /Acme Corp/ })).toBeVisible();
    await page.getByRole('button', { name: 'Review Acme Corp' }).click();
    await expect(page.getByRole('button', { name: 'Accept' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Reject' })).toBeVisible();
  });
}

test('PlatformOperator can open the tenant requests but not review them', async ({ page }) => {
  await signInAs(page, 'PlatformOperator');
  await page.goto('/dashboard');
  await page.getByRole('link', { name: 'Requests' }).click();

  await expect(page.getByRole('row', { name: /Acme Corp/ })).toBeVisible();
  await expect(page.getByRole('button', { name: /^Review / })).toHaveCount(0);
});

test('an operator without a role sees the no access message and no sidebar links', async ({ page }) => {
  await signInAs(page, 'none');
  await page.goto('/dashboard');

  await expect(page.getByRole('alert')).toHaveText("You don't have access to this application");
  await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible();
  await expect(page.getByRole('link')).toHaveCount(0);
});
