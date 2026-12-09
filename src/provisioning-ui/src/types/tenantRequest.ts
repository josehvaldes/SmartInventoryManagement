import type { CreateTenantRequest, TenantRequestResponse } from "@/generated/api/types.gen";

export type TenantRequestInput = CreateTenantRequest;
export type TenantRequest = CreateTenantRequest & TenantRequestResponse;

/** A tenant request as returned by the administration endpoints. */
export type TenantRequestSummary = TenantRequestResponse;

/** Statuses an administrator can set: accept (Invited) or reject (Rejected). */
export type TenantRequestDecision = "Invited" | "Rejected";
