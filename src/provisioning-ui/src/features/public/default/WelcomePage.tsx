import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import {Link} from 'react-router';
export function WelcomePage() {
    return (
        <div className="justify-center items-center border border-green-500 w-full">
            <h2 className="font-bold p-4">Welcome to Smart Provisioning Management System</h2>
            <hr />
            <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
                <Card className="card mt-4">
                    <CardHeader>
                        <CardTitle>Do you need a new tenant?</CardTitle>
                        <CardDescription>Request a new tenant here</CardDescription>
                    </CardHeader>
                    <CardContent>
                        <Link to="/request-tenant" className="mt-2 px-4 py-2 bg-blue-500 text-white rounded">Request</Link>
                        <p className="mt-2 py-4 text-gray-600">Click the button to request a new tenant.</p>
                    </CardContent>
                </Card>
                <Card className="card mt-4">
                    <CardHeader>
                        <CardTitle>Are you an administrator?</CardTitle>
                        <CardDescription>Login here</CardDescription>
                    </CardHeader>
                    <CardContent>
                        <Link to="/dashboard" className="mt-2 px-4 py-2 bg-green-500 text-white rounded">Login</Link>
                        <p className="mt-2 py-4 text-gray-600">Click the button to login as a user.</p>
                    </CardContent>
                </Card>
            </div>
        </div>
    );
}