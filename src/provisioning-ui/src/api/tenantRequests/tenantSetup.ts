
import { existingOwnerTenantSetup, tenantSetup } from '@/generated/api/sdk.gen';
import type { ExistingOwnerSetupInput, TenantSetupRequestInput, TenantSetupRequestResponse } from '@/types/tenantRequest';
import { ApiError } from '@/api/common/apiError';

export async function registerTenant(data: TenantSetupRequestInput): Promise<TenantSetupRequestResponse> {
    
    const { data: result, error, response } = await tenantSetup({ body: data });
    
    if (error || !result) {
        throw ApiError.from(response, error, "Failed to set up the tenant");
    }
    
    return {...result};
}

/**
 * Sets up the tenant for an owner who already has an account (Feature 0006). Throws ApiError with status 401
 * (wrong password or inactive account), 404, 409, 422 or 429 (too many attempts).
 */
export async function registerExistingOwnerTenant(data: ExistingOwnerSetupInput): Promise<TenantSetupRequestResponse> {
    const { data: result, error, response } = await existingOwnerTenantSetup({ body: data });

    if (error || !result) {
        throw ApiError.from(response, error, "Failed to set up the tenant");
    }

    return result;
}
