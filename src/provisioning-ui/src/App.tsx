import './App.css'

import { Routes, Route, Outlet} from 'react-router';
import { RequestLayout, DashboardLayout} from '@/components/layouts';
import { MsalAuthGate } from '@/features/login/components/MsalAuthGate';
import { Homepage } from '@/features/administrative/dashboard/Homepage';
import { WelcomePage } from '@/features/public/default/WelcomePage';
import { RequestTenantForm } from '@/features/public/tenant-request';
import { RequestedTenantRequestsPage } from '@/features/administrative/requested-tenant-requests';
function App() {
  
  return (
    <Routes>
      <Route path="/" element={<WelcomePage />} />
      <Route element={<RequestLayout />}>
        <Route path="/request-tenant" element={<RequestTenantForm/>} />
        <Route path="/request-submitted" element={<><div>Request Submitted Page</div></>} />
      </Route>
      
      <Route element={<MsalAuthGate><Outlet /></MsalAuthGate>}>
        <Route element={<DashboardLayout />}>
          <Route path="/dashboard" element={<Homepage />} />
          <Route path="/requests" element={<RequestedTenantRequestsPage />} />
        </Route>
      </Route>
    </Routes>    
  )
}

export default App
