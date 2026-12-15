import { Sidebar, SidebarContent, SidebarFooter, SidebarHeader, SidebarGroup, SidebarGroupContent, SidebarMenuButton, SidebarMenuItem, SidebarMenu, SidebarGroupLabel } from "../ui/sidebar";
import { Home, Inbox, Search, Settings } from "lucide-react"
import { Link } from "react-router";
import { useOperatorContext } from "@/features/login/hooks/useOperatorContext";
import { REQUESTS_PAGE_CAPABILITIES } from "@/types/operator";

const items = [
  { title: "Home", url: "/dashboard", icon: Home },
  { title: "Requests", url: "/requests", icon: Inbox },
  { title: "Search", url: "/search", icon: Search },
  { title: "Settings", url: "/settings", icon: Settings },
]

export function AppSidebar() {
    const { hasAnyCapability } = useOperatorContext();

    const visibleItems = items.filter((item) => {
      if (item.url === "/requests") {
        return hasAnyCapability(...REQUESTS_PAGE_CAPABILITIES);
      }
      return true;
    });

    return (
    <Sidebar side="left">
      <SidebarHeader />
      <SidebarContent>
        
        <SidebarGroup>
        <SidebarGroupLabel>Applications</SidebarGroupLabel>
          <SidebarGroupContent>
            <SidebarMenu>
              {visibleItems.map((item) => (
                <SidebarMenuItem key={item.title}>
                  <SidebarMenuButton>
                    <Link to={item.url} className="flex items-center gap-2">
                      <item.icon />
                      <span>{item.title}</span>
                    </Link>
                  </SidebarMenuButton>
                </SidebarMenuItem>
              ))}
            </SidebarMenu>
          </SidebarGroupContent>
        </SidebarGroup>

      </SidebarContent>
      <SidebarFooter />
    </Sidebar>
    );
}