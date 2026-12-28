import type { ErrorDetails } from "@/api/common/types";

/** Error thrown by the API functions; keeps the HTTP status so callers can react to it (e.g. 409). */
export class ApiError extends Error {
    readonly status: number;
    /** Validation messages by request property, as the API names them (e.g. OwnerName). */
    readonly errors?: Record<string, string[]>;
    /** Name of the conflicting field, when the API reports one. */
    readonly field?: string;

    constructor(status: number, message: string, details?: Pick<Partial<ErrorDetails>, "errors" | "field">) {
        super(message);
        this.name = "ApiError";
        this.status = status;
        this.errors = details?.errors;
        this.field = details?.field;
    }

    static from(response: Response | undefined, error: unknown, fallback: string): ApiError {
        const details = error as Partial<ErrorDetails> | undefined;
        const message = details?.detail ? `${details.title}: ${details.detail}` : fallback;
        return new ApiError(response?.status ?? details?.status ?? 0, message, details);
    }
}
