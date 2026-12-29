
import { registerExistingOwnerTenant, registerTenant } from '@/api/tenantRequests/tenantSetup';
import type { TenantSetupResponse } from '@/generated/api/types.gen';
import type { ExistingOwnerSetupInput, TenantSetupRequestInput, TenantSetupRequestResponse } from '@/types/tenantRequest';
import { useCallback } from 'react';

export function useSetupTenant() {
    
    const setupTenantRequest = useCallback(async (data: TenantSetupRequestInput): Promise<TenantSetupRequestResponse> => {
        const response: TenantSetupResponse = await registerTenant(data); 
        return response;
    }, []);

    const setupExistingOwnerTenant = useCallback(
        (data: ExistingOwnerSetupInput): Promise<TenantSetupRequestResponse> => registerExistingOwnerTenant(data), []);

    return { setupTenantRequest, setupExistingOwnerTenant };
}