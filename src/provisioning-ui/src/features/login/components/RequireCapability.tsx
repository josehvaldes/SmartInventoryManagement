import type { ReactNode } from "react";
import type { Capability } from "@/types/operator";
import { useOperatorContext } from "../hooks/useOperatorContext";

interface RequireCapabilityProps {
    /** Any one of them is enough. */
    anyOf: Capability[];
    children: ReactNode;
}

export function RequireCapability({ anyOf, children }: RequireCapabilityProps) {
    const { hasAnyCapability } = useOperatorContext();

    if (!hasAnyCapability(...anyOf)) {
        return <p role="alert" className="p-6">You don't have access to this page</p>;
    }
    return children;
}
