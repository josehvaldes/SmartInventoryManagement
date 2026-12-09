import { createTenantRequest, getTenantRequests, updateTenantRequestStatus } from "@/generated/api";
import type { ErrorDetails, PageResponse } from "@/api/common/types";
import { ApiError } from "@/api/common/apiError";
import {
    type TenantRequest,
    type TenantRequestDecision,
    type TenantRequestInput,
    type TenantRequestSummary,
} from "@/types/tenantRequest";

export async function registerTenant(data: TenantRequestInput): Promise<TenantRequest> {
    const { data: response, error } = await createTenantRequest({ body: data });

    if (error || !response) {
        const details = error as Partial<ErrorDetails> | undefined;
        throw new Error(details?.detail ? `${details.title}: ${details.detail}` : "POST failed");
    }
    return { ...data, ...response };
}

/** Tenant requests waiting for an administrator decision (status Requested), oldest first. */
export async function getRequestedTenantRequests(pageNumber: number, pageSize: number): Promise<PageResponse<TenantRequestSummary>> {
    const { data, error, response } = await getTenantRequests({
        query: { status: "Requested", pageNumber, pageSize },
    });

    if (error || !data) {
        throw ApiError.from(response, error, "Failed to load tenant requests");
    }
    return {
        items: data.items ?? [],
        totalCount: data.totalCount ?? 0,
        totalPages: data.totalPages ?? 0,
        hasNextPage: data.hasNextPage ?? false,
        hasPreviousPage: data.hasPreviousPage ?? false,
        pageNumber: data.pageNumber ?? pageNumber,
        pageSize: data.pageSize ?? pageSize,
    };
}

/** Accepts (Invited) or rejects (Rejected) a tenant request. Throws ApiError with status 409 if it was already decided. */
export async function decideTenantRequest(id: string, status: TenantRequestDecision, reason?: string): Promise<TenantRequestSummary> {
    const { data, error, response } = await updateTenantRequestStatus({
        path: { id },
        body: { status, reason: reason?.trim() ? reason.trim() : null },
    });

    if (error || !data) {
        throw ApiError.from(response, error, "Failed to update the tenant request");
    }
    return data;
}
