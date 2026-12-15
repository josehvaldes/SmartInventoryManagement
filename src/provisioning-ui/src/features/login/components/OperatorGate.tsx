import type { ReactNode } from "react";
import { Button } from "@/components/ui/button";
import { useAuthContext } from "../hooks/useAuthContext";
import { useCurrentOperator } from "../hooks/useCurrentOperator";
import { OperatorContextProvider } from "../hooks/useOperatorContext";

interface OperatorGateProps {
    children: ReactNode;
}

/** Shows the application only to operators with a provisioning role. Must be inside MsalAuthGate. */
export function OperatorGate({ children }: OperatorGateProps) {
    const { user, logout } = useAuthContext();
    const { state, retry } = useCurrentOperator(user?.id);

    function signOut() {
        logout().catch((error: unknown) => console.error("Logout failed:", error));
    }

    switch (state.status) {
        case "loaded":
            return <OperatorContextProvider operator={state.operator}>{children}</OperatorContextProvider>;
        case "loading":
            return <CenteredMessage><p role="status">Loading your access...</p></CenteredMessage>;
        case "no-access":
            return (
                <CenteredMessage>
                    <p role="alert">You don't have access to this application</p>
                    <Button onClick={signOut}>Sign out</Button>
                </CenteredMessage>
            );
        case "error":
            return (
                <CenteredMessage>
                    <p role="alert">{state.message}</p>
                    <Button onClick={retry}>Retry</Button>
                </CenteredMessage>
            );
    }
}

function CenteredMessage({ children }: { children: ReactNode }) {
    return <div className="flex min-h-screen flex-col items-center justify-center gap-4">{children}</div>;
}
