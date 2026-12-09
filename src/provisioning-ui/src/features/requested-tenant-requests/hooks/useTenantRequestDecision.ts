import { useCallback, useState } from 'react';
import { decideTenantRequest } from '@/api/tenantRequests/tenantRequests';
import { ApiError } from '@/api/common/apiError';
import type { TenantRequestDecision } from '@/types/tenantRequest';

export type DecisionOutcome = 'decided' | 'already-handled';

/** Sends an administrator decision. A 409 means another administrator already decided the request. */
export function useTenantRequestDecision() {
    const [isSubmitting, setIsSubmitting] = useState(false);
    const [error, setError] = useState<string | null>(null);

    const decide = useCallback(async (id: string, status: TenantRequestDecision, reason?: string): Promise<DecisionOutcome | null> => {
        setIsSubmitting(true);
        setError(null);
        try {
            await decideTenantRequest(id, status, reason);
            return 'decided';
        } catch (e) {
            if (e instanceof ApiError && e.status === 409) {
                return 'already-handled';
            }
            setError(e instanceof Error ? e.message : 'Failed to update the tenant request');
            return null;
        } finally {
            setIsSubmitting(false);
        }
    }, []);

    const clearError = useCallback(() => setError(null), []);

    return { decide, isSubmitting, error, clearError };
}
