import { delay, http, HttpResponse } from 'msw';
import {
    type AcceptTenantInvitationRequest,
    type AcceptTenantInvitationResponse,
    type PagedResponseOfTenantRequestResponse,
    type TenantRequestResponse,
    type UpdateTenantRequestStatusRequest,
    type WhoAmIResponse,
} from '@/generated/api/types.gen';

const ENDPOINT_LATENCY_MS = {
    health: { base: 120, jitter: 80 },
    homepage: { base: 450, jitter: 300 },
    tenants: { base: 800, jitter: 500 },
    tenantRequests: { base: 200, jitter: 150 },
} as const;

async function simulateLatency(
    endpoint: keyof typeof ENDPOINT_LATENCY_MS
): Promise<void> {
    const { base, jitter } = ENDPOINT_LATENCY_MS[endpoint];
    const randomized = base + Math.floor(Math.random() * (jitter + 1));
    await delay(randomized);
}

// Requests whose decision returns 409, as if another administrator handled them first.
export const ALREADY_HANDLED_SLUG = 'globex';

function seedTenantRequests(): TenantRequestResponse[] {
    const daysAgo = (days: number) => new Date(Date.now() - days * 24 * 60 * 60 * 1000).toISOString();
    const request = (id: string, tenantName: string, slug: string, ownerName: string, ownerEmail: string, createdAt: string): TenantRequestResponse => ({
        id,
        tenantName,
        slug,
        ownerName,
        ownerEmail,
        phoneNumber: '+1 555 010 0000',
        status: 'Requested',
        createdAt,
        decidedBy: null,
        decidedAt: null,
        decisionReason: null,
        links: [],
    });
    return [
        request('11111111-1111-1111-1111-111111111111', 'Acme Corp', 'acme-corp', 'Jane Doe', 'jane@acme.test', daysAgo(3)),
        request('22222222-2222-2222-2222-222222222222', 'Globex', ALREADY_HANDLED_SLUG, 'Hank Scorpio', 'hank@globex.test', daysAgo(2)),
        request('33333333-3333-3333-3333-333333333333', 'Initech', 'initech', 'Bill Lumbergh', 'bill@initech.test', daysAgo(1)),
    ];
}

// Invitation codes with a fixed outcome; any other non-empty code is accepted.
export const EXPIRED_INVITATION_CODE = 'expired-code';
export const REVOKED_INVITATION_CODE = 'revoked-code';
export const UNKNOWN_INVITATION_CODE = 'unknown-code';
export const ACCEPTED_TENANT_REQUEST_ID = '44444444-4444-4444-4444-444444444444';

// The mocked operator's role: set this localStorage key to one of the roles below, or to any other value
// (e.g. 'none') for an operator without a role. Without the key the operator is a PlatformAdmin.
export const MOCK_ROLE_KEY = 'mock-role';

const CAPABILITIES_BY_ROLE: Record<string, string[]> = {
    PlatformAdmin: ['hangfire.access', 'invitations.manage', 'tenant-requests.review'],
    PlatformOperator: ['hangfire.access', 'invitations.manage'],
    InvitationApprover: ['invitations.manage', 'tenant-requests.review'],
};

// In-memory state for the mocked admin endpoints; reset on every page load.
const tenantRequests = seedTenantRequests();

export const handlers = [
    http.get('*/api/v1/whoami', async () => {
        await simulateLatency('health');
        const role = localStorage.getItem(MOCK_ROLE_KEY) ?? 'PlatformAdmin';
        const capabilities = CAPABILITIES_BY_ROLE[role];
        if (!capabilities) {
            return new HttpResponse(null, { status: 403 });
        }
        const response: WhoAmIResponse = {
            user: { id: '00000000-0000-0000-0000-000000000001', displayName: 'Mock Operator', email: 'operator@contoso.test' },
            roles: [role],
            capabilities,
        };
        return HttpResponse.json(response);
    }),

    http.post('*/api/v1/public/tenantrequest', async () => {
        await simulateLatency('tenants');
        const response: TenantRequestResponse = {
            id: '1',
            status: 'requested',
            links: [{
                rel: 'self',
                href: 'http://localhost:5174/api/v1/public/tenantrequest/1',
                method: 'POST'
            }]
        };
        return HttpResponse.json(response, { status: 200 });
    }),

    http.post('*/api/v1/public/acceptinvitation', async ({ request }) => {
        await simulateLatency('tenantRequests');
        const { code } = await request.json() as AcceptTenantInvitationRequest;
        const problem = (status: number, title: string, detail: string) =>
            HttpResponse.json({ status, title, detail }, { status });

        if (!code?.trim()) {
            return problem(422, 'Validation Error', 'Invitation code is required.');
        }
        if (code === EXPIRED_INVITATION_CODE) {
            return problem(410, 'Invitation Expired', 'The invitation has expired.');
        }
        if (code === REVOKED_INVITATION_CODE) {
            return problem(409, 'Invitation Revoked', 'The invitation has been revoked.');
        }
        if (code === UNKNOWN_INVITATION_CODE) {
            return problem(404, 'Not Found', 'The invitation was not found.');
        }
        const response: AcceptTenantInvitationResponse = { tenantRequestId: ACCEPTED_TENANT_REQUEST_ID, status: 'Provisioning' };
        return HttpResponse.json(response);
    }),

    http.get('*/api/v1/tenantrequests', async ({ request }) => {
        await simulateLatency('tenantRequests');
        const url = new URL(request.url);
        const status = (url.searchParams.get('status') ?? 'Requested').toLowerCase();
        const pageNumber = Number(url.searchParams.get('pageNumber') ?? 1);
        const pageSize = Number(url.searchParams.get('pageSize') ?? 20);

        const matching = tenantRequests
            .filter((r) => r.status?.toLowerCase() === status)
            .sort((a, b) => (a.createdAt ?? '').localeCompare(b.createdAt ?? ''));
        const totalPages = Math.ceil(matching.length / pageSize);

        const response: PagedResponseOfTenantRequestResponse = {
            items: matching.slice((pageNumber - 1) * pageSize, pageNumber * pageSize),
            totalCount: matching.length,
            pageNumber,
            pageSize,
            totalPages,
            hasPreviousPage: pageNumber > 1,
            hasNextPage: pageNumber < totalPages,
        };
        return HttpResponse.json(response);
    }),

    http.patch('*/api/v1/tenantrequests/:id', async ({ params, request }) => {
        await simulateLatency('tenantRequests');
        const body = await request.json() as UpdateTenantRequestStatusRequest;
        const tenantRequest = tenantRequests.find((r) => r.id === params.id);

        if (!tenantRequest) {
            return HttpResponse.json(
                { status: 404, title: 'Not Found', detail: `Tenant request ${params.id} was not found.` },
                { status: 404 });
        }

        if (tenantRequest.slug === ALREADY_HANDLED_SLUG && tenantRequest.status === 'Requested') {
            // Simulate another administrator deciding first: the request leaves the Requested list.
            tenantRequest.status = 'Invited';
        }

        if (tenantRequest.status !== 'Requested') {
            return HttpResponse.json(
                { status: 409, title: 'Invalid Status Transition', detail: `Tenant request ${params.id} cannot transition from ${tenantRequest.status} to ${body.status}.` },
                { status: 409 });
        }

        tenantRequest.status = body.status;
        tenantRequest.decidedBy = 'e2e.user@contoso.test';
        tenantRequest.decidedAt = new Date().toISOString();
        tenantRequest.decisionReason = body.reason ?? null;
        return HttpResponse.json(tenantRequest);
    }),
];
