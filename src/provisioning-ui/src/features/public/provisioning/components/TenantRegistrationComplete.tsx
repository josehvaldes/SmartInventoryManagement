import { Navigate, useLocation } from 'react-router';
import type { TenantSetupRequestResponse } from '@/types/tenantRequest';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';

/** Shown after a successful setup. The data comes from the POST response through the router state. */
export function TenantRegistrationComplete() {
    const tenant = useLocation().state as TenantSetupRequestResponse | null;
    if (!tenant) return <Navigate to="/" replace />;   // opened directly, without data

    const details = [
        ['Tenant Name', tenant.tenantName],
        ['Slug', tenant.tenantSlug],
        ['Username', tenant.tenantUsername],
        ['Email', tenant.tenantOwnerEmail],
        ['Role', tenant.role],
    ];

    return (
        <div className="mx-auto w-full max-w-xl px-4 py-10">
            <Card className="shadow-sm">
                <CardHeader>
                    <CardTitle>Your tenant is ready</CardTitle>
                    <CardDescription>Use this slug and username to sign in to Smart Inventory.</CardDescription>
                </CardHeader>
                <CardContent>
                    <dl className="flex flex-col gap-4">
                        {details.map(([label, value]) => (
                            <div key={label}>
                                <dt className="text-sm font-medium">{label}</dt>
                                <dd className="text-muted-foreground">{value}</dd>
                            </div>
                        ))}
                    </dl>
                </CardContent>
            </Card>
        </div>
    );
}
