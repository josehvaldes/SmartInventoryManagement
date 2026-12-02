import { test as setup, expect } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';

const authFile = path.join(__dirname, '..', '..', '.auth', 'user.json');
const appConfigFile = path.resolve(
  __dirname, '..', '..', '..', '..', 'src', 'provisioning-ui', 'public', 'config', 'app-config.json');

const appConfig = JSON.parse(fs.readFileSync(appConfigFile, 'utf-8')) as {
  azure: { clientId: string; tenantId: string; apiclientid: string };
};
const { clientId, tenantId, apiclientid } = appConfig.azure;

const base64Url = (value: object | string) =>
  Buffer.from(typeof value === 'string' ? value : JSON.stringify(value)).toString('base64url');

// MSAL does not verify signatures when loading external tokens, so unsigned JWTs are enough.
const fakeJwt = (claims: object) =>
  `${base64Url({ alg: 'none', typ: 'JWT' })}.${base64Url(claims)}.signature`;

const objectId = '00000000-0000-0000-0000-000000000001';
const username = 'e2e.user@contoso.test';
const apiScope = `api://${apiclientid}/provisioning.write`;

setup('seed MSAL cache with a signed-in user', async ({ page }) => {
  const now = Math.floor(Date.now() / 1000);
  const lifetimeSeconds = 24 * 60 * 60;

  const idToken = fakeJwt({
    ver: '2.0',
    iss: `https://login.microsoftonline.com/${tenantId}/v2.0`,
    aud: clientId,
    sub: 'e2e-subject',
    oid: objectId,
    tid: tenantId,
    name: 'E2E User',
    preferred_username: username,
    iat: now,
    nbf: now,
    exp: now + lifetimeSeconds,
  });
  const accessToken = fakeJwt({
    ver: '2.0',
    iss: `https://login.microsoftonline.com/${tenantId}/v2.0`,
    aud: `api://${apiclientid}`,
    oid: objectId,
    tid: tenantId,
    scp: 'provisioning.write',
    iat: now,
    nbf: now,
    exp: now + lifetimeSeconds,
  });
  const tokenResponse = {
    token_type: 'Bearer',
    scope: apiScope,
    expires_in: lifetimeSeconds,
    ext_expires_in: lifetimeSeconds,
    access_token: accessToken,
    id_token: idToken,
    client_info: base64Url({ uid: objectId, utid: tenantId }),
  };
  const request = {
    authority: `https://login.microsoftonline.com/${tenantId}`,
    scopes: [apiScope],
  };

  // MSAL's authority discovery would otherwise call Microsoft Entra ID.
  await page.route('https://login.microsoftonline.com/**', (route) => {
    const url = route.request().url();
    if (url.includes('/discovery/instance')) {
      return route.fulfill({
        json: {
          tenant_discovery_endpoint:
            `https://login.microsoftonline.com/${tenantId}/v2.0/.well-known/openid-configuration`,
          'api-version': '1.1',
          metadata: [{
            preferred_network: 'login.microsoftonline.com',
            preferred_cache: 'login.windows.net',
            aliases: ['login.microsoftonline.com', 'login.windows.net'],
          }],
        },
      });
    }
    return route.fulfill({
      json: {
        authorization_endpoint: `https://login.microsoftonline.com/${tenantId}/oauth2/v2.0/authorize`,
        token_endpoint: `https://login.microsoftonline.com/${tenantId}/oauth2/v2.0/token`,
        end_session_endpoint: `https://login.microsoftonline.com/${tenantId}/oauth2/v2.0/logout`,
        issuer: `https://login.microsoftonline.com/${tenantId}/v2.0`,
        jwks_uri: `https://login.microsoftonline.com/${tenantId}/discovery/v2.0/keys`,
      },
    });
  });

  // A public page, so the auth gate does not start an interactive login.
  await page.goto('/');

  // Vite serves source modules, so the app's own MSAL config can be imported and used to write the cache.
  await page.evaluate(`(async () => {
    const { msalConfig } = await import('/src/utils/msalConfig.ts');
    const { loadExternalTokens } = await import('/@id/@azure/msal-browser');
    await loadExternalTokens(msalConfig, ${JSON.stringify(request)}, ${JSON.stringify(tokenResponse)}, {});
  })()`);

  // The running MSAL instance caches in memory, so reload to make it read what was just stored.
  await page.reload();
  // #root is populated only after MSAL's initialize() has completed.
  await expect(page.locator('#root > *').first()).toBeAttached();
  const cachedToken = await page.evaluate(`(async () => {
    const { getAuthToken } = await import('/src/utils/msalInstance.ts');
    return getAuthToken();
  })()`);
  expect(cachedToken).toBe(accessToken);

  await page.context().storageState({ path: authFile });
});
