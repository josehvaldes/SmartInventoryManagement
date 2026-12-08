import { Outlet } from "react-router"; 
import { SidebarProvider, SidebarTrigger } from "../ui/sidebar";
import { AppSidebar } from "./AppSidebar";
import { ProvisioningHeader } from "./ProvisioningHeader";

export function DashboardLayout() {
    return (
        <>
        <ProvisioningHeader />
        <SidebarProvider>
          <AppSidebar />
          <SidebarTrigger className="" />
          <main>
            <Outlet />
          </main>
        </SidebarProvider>
        </>
        
    );
}