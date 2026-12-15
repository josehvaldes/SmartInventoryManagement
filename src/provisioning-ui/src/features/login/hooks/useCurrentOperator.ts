import { useCallback, useEffect, useState } from "react";
import { ApiError } from "@/api/common/apiError";
import { getCurrentOperator } from "@/api/whoami/whoami";
import type { Operator } from "@/types/operator";

type LoadResult =
    | { status: "loaded"; operator: Operator }
    | { status: "no-access" }
    | { status: "error"; message: string };

/** Loads the operator's roles and capabilities; loads them again when another user signs in. */
export function useCurrentOperator(userId: string | undefined) {
    const [reloadCount, setReloadCount] = useState(0);
    const [result, setResult] = useState<{ key: string; value: LoadResult } | null>(null);

    // Each load has a key; the state is "loading" until the result for the current key arrives.
    const key = `${userId}:${reloadCount}`;

    useEffect(() => {
        let cancelled = false;
        getCurrentOperator()
            .then((operator): LoadResult => ({ status: "loaded", operator }))
            .catch((error: unknown): LoadResult => error instanceof ApiError && error.status === 403
                ? { status: "no-access" }
                : { status: "error", message: error instanceof Error ? error.message : "Failed to load your access" })
            .then((value) => {
                if (!cancelled) setResult({ key, value });
            });
        return () => { cancelled = true; };
    }, [key]);

    const retry = useCallback(() => setReloadCount((count) => count + 1), []);

    const state: LoadResult | { status: "loading" } = result?.key === key ? result.value : { status: "loading" };
    return { state, retry };
}
