
import { createTenantRequest } from "@/generated/api";
import type { ErrorDetails } from "@/api/common/types";
import {type TenantRequest, type TenantRequestInput} from "@/types/tenantRequest";

export async function registerTenant(data: TenantRequestInput): Promise<TenantRequest> {
    const { data: response, error } = await createTenantRequest({ body: data });

    if (error || !response) {
        const details = error as Partial<ErrorDetails> | undefined;
        throw new Error(details?.detail ? `${details.title}: ${details.detail}` : "POST failed");
    }
    return { ...data, ...response };
}