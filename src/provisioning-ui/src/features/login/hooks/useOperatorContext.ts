import { createContext, createElement, useContext, type ReactNode } from "react";
import type { Capability, Operator } from "@/types/operator";

interface OperatorContextProviderProps {
    children: ReactNode;
    operator: Operator;
}

const OperatorContext = createContext<Operator | null>(null);

export function OperatorContextProvider({ children, operator }: OperatorContextProviderProps) {
    return createElement(OperatorContext.Provider, { value: operator }, children);
}

/** The signed-in operator. Hiding UI elements is only for usability: the API enforces the access. */
export function useOperatorContext() {
    const operator = useContext(OperatorContext);

    if (operator === null) {
        throw new Error("useOperatorContext must be used inside an OperatorContextProvider.");
    }

    const hasAnyCapability = (...capabilities: Capability[]) =>
        capabilities.some((capability) => operator.capabilities.includes(capability));

    return { operator, hasAnyCapability };
}
