import './App.css'

import { Routes, Route, Outlet} from 'react-router';
import { RequestLayout, DashboardLayout} from '@/components/layouts';
import { MsalAuthGate } from '@/features/login/components/MsalAuthGate';
import { OperatorGate } from '@/features/login/components/OperatorGate';
import { RequireCapability } from '@/features/login/components/RequireCapability';
import { REQUESTS_PAGE_CAPABILITIES } from '@/types/operator';
import { Homepage } from '@/features/administrative/dashboard/Homepage';
import { WelcomePage } from '@/features/public/default/WelcomePage';
import { RequestTenantForm } from '@/features/public/tenant-request';
import { TenantProvisioningWelcome } from '@/features/public/provisioning';
import { RequestedTenantRequestsPage } from '@/features/administrative/requested-tenant-requests';
import { TenantRegistrationComplete } from '@/features/public/provisioning/components/TenantRegistrationComplete';

function App() {
  
  return (
    <Routes>
      <Route path="/" element={<WelcomePage />} />
      {/* Public: the tenant owner opens it from the invitation email and is not an Entra user. */}
      <Route path="/provisioning" element={<TenantProvisioningWelcome />} />
      <Route path="/provisioning/complete" element={<TenantRegistrationComplete />} />
      <Route element={<RequestLayout />}>
        <Route path="/request-tenant" element={<RequestTenantForm/>} />
        <Route path="/request-submitted" element={<><div>Request Submitted Page</div></>} />
      </Route>
      
      <Route element={<MsalAuthGate><OperatorGate><Outlet /></OperatorGate></MsalAuthGate>}>
        <Route element={<DashboardLayout />}>
          <Route path="/dashboard" element={<Homepage />} />
          <Route path="/requests" element={
            <RequireCapability anyOf={REQUESTS_PAGE_CAPABILITIES}><RequestedTenantRequestsPage /></RequireCapability>
          } />
        </Route>
      </Route>
    </Routes>    
  )
}

export default App
