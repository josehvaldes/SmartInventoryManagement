import type { CreateTenantRequest, TenantRequestResponse } from "@/generated/api/types.gen";

export type TenantRequestInput = CreateTenantRequest;
export type TenantRequest = CreateTenantRequest & TenantRequestResponse;
