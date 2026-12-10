
import { useCallback } from 'react';
import { registerTenant } from '@/api/tenantRequests/tenantRequests';
import { type TenantRequest, type TenantRequestInput } from '@/types/tenantRequest';

export function useTenantRequestRegistration() {

      const registerTenantRequest = useCallback(async (data: TenantRequestInput): Promise<TenantRequest> => {
        const response : TenantRequest = await registerTenant(data)
        return response;
      }, []);

      return { registerTenantRequest };
}