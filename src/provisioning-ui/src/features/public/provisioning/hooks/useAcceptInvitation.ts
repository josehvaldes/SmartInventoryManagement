import { useEffect, useRef, useState } from 'react';
import { acceptInvitation, type AcceptedInvitation } from '@/api/tenantInvitations/tenantInvitations';
import { ApiError } from '@/api/common/apiError';

export type InvitationState =
    | { kind: 'accepting' }
    | ({ kind: 'accepted' } & AcceptedInvitation)
    | { kind: 'expired' }
    | { kind: 'invalid' }
    | { kind: 'error'; message: string };

/** Posts the invitation code once and reports the outcome. A missing code is invalid without calling the API. */
export function useAcceptInvitation(code: string | null): InvitationState {
    const [state, setState] = useState<InvitationState>(() => (code ? { kind: 'accepting' } : { kind: 'invalid' }));
    // StrictMode runs effects twice in development; the API is idempotent, but one request is enough.
    const requestedCode = useRef<string | null>(null);

    useEffect(() => {
        if (!code || requestedCode.current === code) {
            return;
        }
        requestedCode.current = code;

        acceptInvitation(code)
            .then((invitation) => setState({ kind: 'accepted', ...invitation }))
            .catch((e: unknown) => {
                if (e instanceof ApiError && e.status === 410) {
                    setState({ kind: 'expired' });
                } else if (e instanceof ApiError && [404, 409, 422].includes(e.status)) {
                    setState({ kind: 'invalid' });
                } else {
                    setState({ kind: 'error', message: 'We could not check your invitation. Please try again later.' });
                }
            });
    }, [code]);

    return state;
}
