// The names come from src/config/featuremapping.json (the API maps its policies to them).
export const CAPABILITIES = {
    hangfireAccess: "hangfire.access",
    manageInvitations: "invitations.manage",
    reviewTenantRequests: "tenant-requests.review",
} as const;

export type Capability = (typeof CAPABILITIES)[keyof typeof CAPABILITIES];

/** The signed-in operator, as returned by the whoami endpoint. */
export type Operator = {
    id: string | null;
    displayName: string | null;
    email: string | null;
    roles: string[];
    capabilities: string[];
};

/** Any one of these capabilities opens the tenant requests page. */
export const REQUESTS_PAGE_CAPABILITIES: Capability[] = [
    CAPABILITIES.reviewTenantRequests,
    CAPABILITIES.manageInvitations,
];
