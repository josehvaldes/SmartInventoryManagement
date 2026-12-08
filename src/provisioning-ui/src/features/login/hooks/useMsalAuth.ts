import { InteractionStatus } from "@azure/msal-browser";
import { useMsal } from "@azure/msal-react";
import { useCallback } from "react";
import { apiScopes } from "@/utils/apiScopes";

export const useMsalAuth = () => {
    const { instance, accounts, inProgress } = useMsal();
    const account = instance.getActiveAccount() ?? accounts[0] ?? null;
    const isAuthenticated = account !== null;
    const isLoading = inProgress !== InteractionStatus.None;

    const login = useCallback(async () => {
        try 
        {
            console.log("Starting login process...");
            const response = await instance.loginPopup({ scopes: apiScopes });

            if (response.account) {
                instance.setActiveAccount(response.account);
            }

        } catch (error) {
            console.error("Login failed:", error);
            throw error;
        }
        
    }, [instance]);

    const logout = async () => {
        await instance.logoutPopup({ account: account ?? undefined });
    };

    return { account, isAuthenticated, isLoading, login, logout };
};