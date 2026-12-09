import type { ErrorDetails } from "@/api/common/types";

/** Error thrown by the API functions; keeps the HTTP status so callers can react to it (e.g. 409). */
export class ApiError extends Error {
    readonly status: number;

    constructor(status: number, message: string) {
        super(message);
        this.name = "ApiError";
        this.status = status;
    }

    static from(response: Response | undefined, error: unknown, fallback: string): ApiError {
        const details = error as Partial<ErrorDetails> | undefined;
        const message = details?.detail ? `${details.title}: ${details.detail}` : fallback;
        return new ApiError(response?.status ?? details?.status ?? 0, message);
    }
}
