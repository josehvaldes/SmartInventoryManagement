
import { registerTenant } from '@/api/tenantRequests/tenantSetup';
import type { TenantSetupResponse } from '@/generated/api/types.gen';
import type { TenantSetupRequestInput, TenantSetupRequestResponse } from '@/types/tenantRequest';
import { useCallback } from 'react';

export function useSetupTenant() {
    
    const setupTenantRequest = useCallback(async (data: TenantSetupRequestInput): Promise<TenantSetupRequestResponse> => {
        const response: TenantSetupResponse = await registerTenant(data); 
        return response;
    }, []);
        
    
    return {setupTenantRequest};
}