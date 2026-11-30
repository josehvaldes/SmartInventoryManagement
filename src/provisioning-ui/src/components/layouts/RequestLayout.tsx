
import { Outlet } from "react-router";  
export function RequestLayout() {
    return (
        <div className="request-layout">
            <header className="request-header border border-red-500 ">
                Request Layout Header
            </header>
            <Outlet />
            <footer className="request-footer border border-blue-500 ">
                Request Layout Footer
            </footer>
        </div>
    );
}