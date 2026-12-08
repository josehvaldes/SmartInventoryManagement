import { useAuthContext } from "@/features/login/hooks/useAuthContext";
    
export function ProvisioningHeader() {
    const { user } = useAuthContext();
    return (
        <div className="header border border-red-500 ml-41">
            <div className="flex justify-between items-center">
                <div></div>
                <div className="text-xl font-bold">
                    Provisioning System 
                </div>
                <div className="">
                    {user && 
                    <div className="text-right text-sm">
                        <div>Logged in as:</div>
                        <div>{user.username}</div>
                    </div>
                    
                    }    
                </div>
                    
            </div>
        </div>
    );
}