import { useSearchParams } from 'react-router';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { useAcceptInvitation, type InvitationState } from '../hooks/useAcceptInvitation';

/**
 * Landing page of the invitation email link: /provisioning?code=...
 * Accepts the invitation, then shows the first page of the provisioning wizard (under construction).
 */
export function TenantProvisioningWelcome() {
    const [searchParams] = useSearchParams();
    const state = useAcceptInvitation(searchParams.get('code'));

    return (
        <div className="flex justify-center w-full p-6">
            <Card className="w-full max-w-xl" data-testid="tenant-provisioning-welcome">
                <StateContent state={state} />
            </Card>
        </div>
    );
}

function StateContent({ state }: { state: InvitationState }) {
    switch (state.kind) {
        case 'accepting':
            return (
                <CardHeader>
                    <CardTitle>Checking your invitation…</CardTitle>
                </CardHeader>
            );
        case 'accepted':
            return (
                <>
                    <CardHeader>
                        <CardTitle>Welcome! Your invitation is accepted</CardTitle>
                        <CardDescription>Tenant setup</CardDescription>
                    </CardHeader>
                    <CardContent>
                        <p className="text-gray-600">Under construction</p>
                    </CardContent>
                </>
            );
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
