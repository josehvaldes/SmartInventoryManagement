import { useSearchParams } from 'react-router';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { useAcceptInvitation, type InvitationState } from '../hooks/useAcceptInvitation';
import { ExistingOwnerSetupForm } from './ExistingOwnerSetupForm';
import { TenantSetupForm } from './TenantSetupForm';

/**
 * Landing page of the invitation email link: /provisioning?code=...
 * Accepts the invitation, then shows the tenant setup form.
 */
export function TenantProvisioningWelcome() {
    const [searchParams] = useSearchParams();

    const state = useAcceptInvitation(searchParams.get('code'));

    return (
        <div className="mx-auto w-full max-w-xl px-4 py-10">
            <Card className="shadow-sm">
                <StateContent state={state} searchParams={searchParams} />
            </Card>
        </div>
    );
}

function StateContent({ state, searchParams }: { state: InvitationState, searchParams: URLSearchParams }) {
    
    switch (state.kind) {
        case 'accepting':
            return (
                <CardHeader>
                    <CardTitle>Checking your invitation…</CardTitle>
                </CardHeader>
            );
        case 'accepted':
            if (state.status === 'Completed') {
                    return (
                        <CardHeader>
                            <CardTitle>This tenant is already set up</CardTitle>
                            <CardDescription>Tenant setup has already been completed.</CardDescription>
                        </CardHeader>
                    );
                }
            return state.ownerHasAccount
                ? <ExistingOwnerSetupForm code={searchParams.get('code') ?? ''} invitation={state} />
                : <TenantSetupForm code={searchParams.get('code') ?? ''} invitation={state} />;
                
        case 'expired':
            return (
                <>
                    <CardHeader>
                        <CardTitle>This invitation has expired</CardTitle>
                    </CardHeader>
                    <CardContent>
                        <p className="text-gray-600">Please contact us to request a new invitation.</p>
                    </CardContent>
                </>
            );
        case 'invalid':
            return (
                <>
                    <CardHeader>
                        <CardTitle>This invitation is not valid</CardTitle>
                    </CardHeader>
                    <CardContent>
                        <p className="text-gray-600">Check that you opened the full link from your invitation email.</p>
                    </CardContent>
                </>
            );
        case 'error':
            return (
                <>
                    <CardHeader>
                        <CardTitle>Something went wrong</CardTitle>
                    </CardHeader>
                    <CardContent>
                        <p className="text-gray-600">{state.message}</p>
                    </CardContent>
                </>
            );
    }
}
