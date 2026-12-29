
interface PageResponse<T> {
    items: T[];
    totalCount: number;
    totalPages: number;
    hasNextPage: boolean;
    hasPreviousPage: boolean;
    pageNumber: number;
    pageSize: number;
}

interface ErrorDetails {
    status: number;
    title: string;
    detail: string;
    instance: string;
    /** Validation messages by request property (422). */
    errors?: Record<string, string[]>;
    /** What conflicts in a 409 of the tenant setup endpoints: username, email, slug or status. */
    field?: string;
}

export type {PageResponse, ErrorDetails };