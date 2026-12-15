import { getWhoAmI } from "@/generated/api";
import { ApiError } from "@/api/common/apiError";
import type { Operator } from "@/types/operator";

/** The signed-in operator. Throws ApiError with status 403 if they have no provisioning role. */
export async function getCurrentOperator(): Promise<Operator> {
    const { data, error, response } = await getWhoAmI();

    if (error || !data) {
        throw ApiError.from(response, error, "Failed to load your access");
    }
    return {
        id: data.user?.id ?? null,
        displayName: data.user?.displayName ?? null,
        email: data.user?.email ?? null,
        roles: data.roles ?? [],
        capabilities: data.capabilities ?? [],
    };
}
