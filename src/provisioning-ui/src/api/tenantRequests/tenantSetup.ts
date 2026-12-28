
import { tenantSetup } from '@/generated/api/sdk.gen';
import type { TenantSetupRequestInput, TenantSetupRequestResponse } from '@/types/tenantRequest';
import { ApiError } from '@/api/common/apiError';

export async function registerTenant(data: TenantSetupRequestInput): Promise<TenantSetupRequestResponse> {
    
    const { data: result, error, response } = await tenantSetup({ body: data });
    
    if (error || !result) {
        throw ApiError.from(response, error, "Failed to set up the tenant");
    }
    
    return {...result};
}