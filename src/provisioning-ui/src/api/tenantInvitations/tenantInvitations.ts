import { acceptTenantInvitation } from "@/generated/api";
import { ApiError } from "@/api/common/apiError";

export type AcceptedInvitation = {
    tenantRequestId: string;
    status: string;
    tenantName: string;
    slug: string;
    ownerName: string;
    ownerEmail: string;
    /** The owner's email already has an account, so the setup asks for its password. */
    ownerHasAccount: boolean;
};

/**
 * Accepts the tenant owner's invitation with the code from the invitation email (Feature 0002).
 * Idempotent: accepting again returns the same request. Throws ApiError with status 410 (expired),
 * 409 (revoked), 404 (unknown code) or 422 (invalid code).
 */
export async function acceptInvitation(code: string): Promise<AcceptedInvitation> {
    const { data, error, response } = await acceptTenantInvitation({ body: { code } });

    if (error || !data?.tenantRequestId) {
        throw ApiError.from(response, error, "Failed to accept the invitation");
    }
    return { tenantRequestId: data.tenantRequestId, 
        status: data.status ?? "", 
        tenantName: data.tenantName ?? "", 
        slug: data.slug ?? "", 
        ownerName: data.ownerName ?? "", 
        ownerEmail: data.ownerEmail ?? "",
        ownerHasAccount: data.ownerHasAccount ?? false };
}
