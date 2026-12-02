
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
}

export type {PageResponse, ErrorDetails };