import { useId, useState } from 'react';
import { AlertCircle, Loader2, MoreHorizontal } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Popover, PopoverContent, PopoverDescription, PopoverTitle, PopoverTrigger } from '@/components/ui/popover';
import type { TenantRequestDecision, TenantRequestSummary } from '@/types/tenantRequest';
import { useTenantRequestDecision, type DecisionOutcome } from '../hooks/useTenantRequestDecision';

interface TenantRequestDecisionPopoverProps {
    request: TenantRequestSummary;
    onDecided: (outcome: DecisionOutcome, decision: TenantRequestDecision) => void;
}

/** One action button per row: opens a popup to accept or reject the request, with an optional reason (required to reject). */
export function TenantRequestDecisionPopover({ request, onDecided }: TenantRequestDecisionPopoverProps) {
    const [open, setOpen] = useState(false);
    const [reason, setReason] = useState('');
    const { decide, isSubmitting, error, clearError } = useTenantRequestDecision();
    const reasonId = useId();

    const hasReason = reason.trim().length > 0;

    function handleOpenChange(nextOpen: boolean) {
        if (isSubmitting) return;
        setOpen(nextOpen);
        if (!nextOpen) {
            setReason('');
            clearError();
        }
    }

    async function submit(decision: TenantRequestDecision) {
        if (!request.id) return;
        const outcome = await decide(request.id, decision, reason);
        if (outcome) {
            setOpen(false);
            setReason('');
            onDecided(outcome, decision);
        }
    }

    return (
        <Popover open={open} onOpenChange={handleOpenChange}>
            <PopoverTrigger
                render={
                    <Button variant="outline" size="sm" aria-label={`Review ${request.tenantName}`}>
                        <MoreHorizontal className="size-4" />
                        Review
                    </Button>
                }
            />
            <PopoverContent>
                <PopoverTitle>Review {request.tenantName}</PopoverTitle>
                <PopoverDescription>
                    Accept to invite {request.ownerName}, or reject with a reason.
                </PopoverDescription>

                <div className="flex flex-col gap-1.5">
                    <label htmlFor={reasonId} className="text-sm font-medium">
                        Reason
                    </label>
                    <textarea
                        id={reasonId}
                        rows={3}
                        maxLength={500}
                        value={reason}
                        onChange={(e) => setReason(e.target.value)}
                        placeholder="Optional to accept, required to reject"
                        className="w-full rounded-lg border border-input bg-transparent px-2.5 py-1.5 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
                    />
                </div>

                {error && (
                    <p role="alert" className="flex items-center gap-2 rounded-lg bg-destructive/10 px-3 py-2 text-sm text-destructive">
                        <AlertCircle className="size-4 shrink-0" />
                        {error}
                    </p>
                )}

                <div className="flex justify-end gap-2">
                    <Button
                        variant="destructive"
                        disabled={isSubmitting || !hasReason}
                        onClick={() => submit('Rejected')}
                    >
                        Reject
                    </Button>
                    <Button disabled={isSubmitting} onClick={() => submit('Invited')}>
                        {isSubmitting && <Loader2 className="size-4 animate-spin" />}
                        Accept
                    </Button>
                </div>
            </PopoverContent>
        </Popover>
    );
}
