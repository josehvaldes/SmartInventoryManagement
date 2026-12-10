import { useCallback, useEffect, useState } from 'react';
import { getRequestedTenantRequests } from '@/api/tenantRequests/tenantRequests';
import type { PageResponse } from '@/api/common/types';
import type { TenantRequestSummary } from '@/types/tenantRequest';

export const REQUESTED_PAGE_SIZE = 20;

type LoadResult =
    | { key: string; page: PageResponse<TenantRequestSummary>; error: null }
    | { key: string; page: null; error: string };

/**
 * Loads one page of tenant requests in Requested status.
 * Call `refresh` after a decision so the decided request leaves the list.
 */
export function useRequestedTenantRequests() {
    const [pageNumber, setPageNumber] = useState(1);
    const [reloadCount, setReloadCount] = useState(0);
    const [result, setResult] = useState<LoadResult | null>(null);

    // Each load has a key; the list is "loading" until the result for the current key arrives.
    const key = `${pageNumber}:${reloadCount}`;

    useEffect(() => {
        let cancelled = false;
        getRequestedTenantRequests(pageNumber, REQUESTED_PAGE_SIZE)
            .then((page) => {
                if (cancelled) return;
                // A decision can empty the last page: step back to the previous one.
                if (page.items.length === 0 && pageNumber > 1) {
                    setPageNumber((current) => current - 1);
                    return;
                }
                setResult({ key, page, error: null });
            })
            .catch((error: unknown) => {
                if (cancelled) return;
                setResult({ key, page: null, error: error instanceof Error ? error.message : 'Failed to load tenant requests' });
            });
        return () => { cancelled = true; };
    }, [key, pageNumber]);

    const refresh = useCallback(() => setReloadCount((count) => count + 1), []);
    const nextPage = useCallback(() => setPageNumber((current) => current + 1), []);
    const previousPage = useCallback(() => setPageNumber((current) => Math.max(1, current - 1)), []);

    const isLoading = result?.key !== key;

    return {
        page: result?.page ?? null,
        error: result?.error ?? null,
        isLoading,
        refresh,
        nextPage,
        previousPage,
    };
}
