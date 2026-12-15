import { useState } from 'react';
import { AlertCircle, CheckCircle2, Inbox } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useOperatorContext } from '@/features/login/hooks/useOperatorContext';
import { CAPABILITIES } from '@/types/operator';
import type { TenantRequestDecision } from '@/types/tenantRequest';
import { useRequestedTenantRequests } from '../hooks/useRequestedTenantRequests';
import type { DecisionOutcome } from '../hooks/useTenantRequestDecision';
import { TenantRequestDecisionPopover } from './TenantRequestDecisionPopover';

type Notice = { kind: 'success' | 'warning'; message: string };

const dateFormatter = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

function formatDate(value?: string) {
    return value ? dateFormatter.format(new Date(value)) : '';
}

export function RequestedTenantRequestsPage() {
    const { page, error, isLoading, refresh, nextPage, previousPage } = useRequestedTenantRequests();
    const { hasAnyCapability } = useOperatorContext();
    const canReview = hasAnyCapability(CAPABILITIES.reviewTenantRequests);
    const [notice, setNotice] = useState<Notice | null>(null);

    function handleDecided(outcome: DecisionOutcome, decision: TenantRequestDecision) {
        setNotice(outcome === 'already-handled'
            ? { kind: 'warning', message: 'This request was already handled by another administrator.' }
            : { kind: 'success', message: decision === 'Invited' ? 'Request accepted.' : 'Request rejected.' });
        refresh();
    }

    return (
        <section className="flex w-full flex-col gap-4 p-6" aria-labelledby="requested-tenant-requests-title">
            <div>
                <h2 id="requested-tenant-requests-title" className="text-xl font-semibold">Requested Tenant Requests</h2>
                <p className="text-sm text-muted-foreground">Tenant requests waiting for a decision, oldest first.</p>
            </div>

            {notice && (
                <p
                    role="status"
                    className={notice.kind === 'success'
                        ? 'flex items-center gap-2 rounded-lg bg-green-500/10 px-3 py-2 text-sm text-green-700 dark:text-green-400'
                        : 'flex items-center gap-2 rounded-lg bg-amber-500/10 px-3 py-2 text-sm text-amber-700 dark:text-amber-400'}
                >
                    {notice.kind === 'success' ? <CheckCircle2 className="size-4 shrink-0" /> : <AlertCircle className="size-4 shrink-0" />}
                    {notice.message}
                </p>
            )}

            {isLoading && !page && <LoadingRows />}

            {!isLoading && error && (
                <div role="alert" className="flex items-center justify-between gap-2 rounded-lg bg-destructive/10 px-3 py-2 text-sm text-destructive">
                    <span className="flex items-center gap-2">
                        <AlertCircle className="size-4 shrink-0" />
                        {error}
                    </span>
                    <Button variant="outline" size="sm" onClick={refresh}>Retry</Button>
                </div>
            )}

            {page && !error && page.items.length === 0 && (
                <div className="flex flex-col items-center gap-2 rounded-lg border border-dashed p-10 text-muted-foreground">
                    <Inbox className="size-6" />
                    <p>No pending requests</p>
                </div>
            )}

            {page && !error && page.items.length > 0 && (
                <>
                    <div className="overflow-x-auto rounded-lg border">
                        <table className="w-full text-sm" aria-busy={isLoading}>
                            <thead className="bg-muted/50 text-left text-muted-foreground">
                                <tr>
                                    <th scope="col" className="px-3 py-2 font-medium">Tenant</th>
                                    <th scope="col" className="px-3 py-2 font-medium">Slug</th>
                                    <th scope="col" className="px-3 py-2 font-medium">Owner</th>
                                    <th scope="col" className="px-3 py-2 font-medium">Email</th>
                                    <th scope="col" className="px-3 py-2 font-medium">Phone</th>
                                    <th scope="col" className="px-3 py-2 font-medium">Requested</th>
                                    {canReview && <th scope="col" className="px-3 py-2"><span className="sr-only">Actions</span></th>}
                                </tr>
                            </thead>
                            <tbody>
                                {page.items.map((request) => (
                                    <tr key={request.id} className="border-t">
                                        <td className="px-3 py-2 font-medium">{request.tenantName}</td>
                                        <td className="px-3 py-2">{request.slug}</td>
                                        <td className="px-3 py-2">{request.ownerName}</td>
                                        <td className="px-3 py-2">{request.ownerEmail}</td>
                                        <td className="px-3 py-2">{request.phoneNumber}</td>
                                        <td className="px-3 py-2 whitespace-nowrap">{formatDate(request.createdAt)}</td>
                                        {canReview && (
                                            <td className="px-3 py-2 text-right">
                                                <TenantRequestDecisionPopover request={request} onDecided={handleDecided} />
                                            </td>
                                        )}
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>

                    {(page.hasPreviousPage || page.hasNextPage) && (
                        <div className="flex items-center justify-end gap-2 text-sm text-muted-foreground">
                            <span>Page {page.pageNumber} of {page.totalPages}</span>
                            <Button variant="outline" size="sm" disabled={!page.hasPreviousPage || isLoading} onClick={previousPage}>Previous</Button>
                            <Button variant="outline" size="sm" disabled={!page.hasNextPage || isLoading} onClick={nextPage}>Next</Button>
                        </div>
                    )}
                </>
            )}
        </section>
    );
}

function LoadingRows() {
    return (
        <div className="flex flex-col gap-2" aria-label="Loading tenant requests">
            {Array.from({ length: 3 }, (_, i) => <Skeleton key={i} className="h-10 w-full" />)}
        </div>
    );
}
