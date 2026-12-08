import { delay, http, HttpResponse } from 'msw';
import { type TenantRequestResponse } from '@/generated/api/types.gen';

const ENDPOINT_LATENCY_MS = {
    health: { base: 120, jitter: 80 },
    homepage: { base: 450, jitter: 300 },
    tenants: { base: 800, jitter: 500 },
} as const;

async function simulateLatency(
    endpoint: keyof typeof ENDPOINT_LATENCY_MS
): Promise<void> {
    const { base, jitter } = ENDPOINT_LATENCY_MS[endpoint];
    const randomized = base + Math.floor(Math.random() * (jitter + 1));
    await delay(randomized);
}

export const handlers = [
    http.post('http://localhost:5174/api/v1/public/tenantrequest', async () => {
        await simulateLatency('tenants');
        const response: TenantRequestResponse = {
            id: '1',
            invitationCode: 'INVITE-1234',
            status: 'requested',
            links: [{
                rel: 'self',
                href: 'http://localhost:5174/api/v1/public/tenantrequest/1',
                method: 'POST'
            }] 
        }; 
        return HttpResponse.json(response, { status: 200 });
    })
]