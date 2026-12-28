
import type { AcceptedInvitation } from '@/api/tenantInvitations/tenantInvitations';
import { useNavigate } from 'react-router';
import { Button } from '@/components/ui/button';
import { CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import type { TenantSetupRequestInput, TenantSetupRequestResponse } from '@/types/tenantRequest';
import { AlertCircle, Loader2 } from 'lucide-react';
import { useState } from 'react';
import { useSetupTenant } from '../hooks/useSetupTenant';
import { Field } from './Field';
import { toSetupErrors, validateSetup, type SetupFieldErrors } from './tenantSetupErrors';

export function TenantSetupForm({ code, invitation }: {code: string, invitation: AcceptedInvitation }) {
    const navigate = useNavigate();
    // Only editable values are state; the rest is read from the invitation.
    const [ownerName, setOwnerName] = useState(invitation.ownerName);
    const [tenantUsername, setTenantUsername] = useState('');
    const [password, setPassword] = useState('');
    const [confirmPassword, setConfirmPassword] = useState('');
    const [status, setStatus] = useState<'idle' | 'submitting' | 'error'>('idle');
    const [errorMessage, setErrorMessage] = useState<string | null>(null);
    const [fieldErrors, setFieldErrors] = useState<SetupFieldErrors>({});
    const { setupTenantRequest } = useSetupTenant();
    const email = invitation.ownerEmail ?? '';
    const role = 'Admin';
    
    const isSubmitting = status === 'submitting';

    async function handleSubmit(e: React.SubmitEvent) {
        e.preventDefault();
        try {
            const setupInput:TenantSetupRequestInput = {
                code: code,
                ownerName,
                tenantUsername,
                password,
                confirmPassword
            }
            const invalidFields = validateSetup(setupInput);
            setFieldErrors(invalidFields);
            setErrorMessage(null);
            if (Object.keys(invalidFields).length > 0) {
                setStatus('idle');
                return;
            }
            setStatus('submitting');
            const result : TenantSetupRequestResponse = await setupTenantRequest(setupInput);
            navigate('/provisioning/complete', { state: result, replace: true });

        } catch (error) {
            const { fields, message } = toSetupErrors(error);
            setFieldErrors(fields);
            setErrorMessage(message);
            setStatus('error');
        }
    }

    return (
        <>
            <CardHeader>
                <CardTitle>Tenant set up</CardTitle>
                <CardDescription>Fill in the details to set up your tenant</CardDescription>
            </CardHeader>
            <form onSubmit={handleSubmit} className="contents" aria-label="Tenant Setup form">
                        <CardContent className="flex flex-col gap-5">
                            <div className="grid gap-4 md:grid-cols-2">
                                <Field id="tenantName" label="Tenant Name">
                                    <Input id="tenantName" type="text" value={invitation.tenantName} readOnly className="bg-gray-100" />
                                </Field>
                                <Field id="slug" label="Slug">
                                    <Input id="slug" type="text" value={invitation.slug} readOnly className="bg-gray-100" />
                                </Field>
                            </div>

                            <Field id="ownerName" label="Owner Name" error={fieldErrors.ownerName}>
                                <Input id="ownerName" 
                                    type="text"
                                    name="ownerName"
                                    placeholder="Enter your owner name"
                                    required
                                    value={ownerName}
                                    onChange={(e) => { setOwnerName(e.target.value) }}
                                        aria-invalid={!!fieldErrors.ownerName}
                                        aria-describedby={fieldErrors.ownerName ? 'ownerName-error' : undefined}
                                 />
                            </Field>

                            <div className="grid gap-4 md:grid-cols-2">
                                <Field id="tenantUsername" label="Tenant Username" error={fieldErrors.tenantUsername}>
                                    <Input id="tenantUsername" 
                                        type="text"
                                        name="tenantUsername"
                                        placeholder="Enter your tenant username"
                                        required
                                        value={tenantUsername}
                                        onChange={(e) => { setTenantUsername(e.target.value) }}
                                        aria-invalid={!!fieldErrors.tenantUsername}
                                        aria-describedby={fieldErrors.tenantUsername ? 'tenantUsername-error' : undefined}
                                    />
                                </Field>
                                
                                <Field id="email" label="Email" error={fieldErrors.email}>
                                    <Input id="email" 
                                        type="email"
                                        name="email"
                                        placeholder="Enter your email"
                                        required
                                        value={email}
                                        readOnly
                                        aria-invalid={!!fieldErrors.email}
                                        aria-describedby={fieldErrors.email ? 'email-error' : undefined}
                                        className="bg-gray-100"
                                    />
                                </Field>
                            </div>

                            <div className="grid gap-4 md:grid-cols-2"> 
                                <Field id="password" label="Password" hint="At least 12 characters" error={fieldErrors.password}>
                                    <Input id="password" 
                                        type="password"
                                        name="password"
                                        placeholder="Enter your password"
                                        required
                                        value={password}
                                        onChange={(e) => { setPassword(e.target.value) }}
                                        aria-invalid={!!fieldErrors.password}
                                        aria-describedby={fieldErrors.password ? 'password-error' : undefined}
                                    />
                                </Field>
                                <Field id="confirmPassword" label="Confirm Password" error={fieldErrors.confirmPassword}>
                                    <Input id="confirmPassword" 
                                        type="password"
                                        name="confirmPassword"
                                        placeholder="Confirm your password"
                                        required
                                        value={confirmPassword}
                                        onChange={(e) => { setConfirmPassword(e.target.value) }}
                                        aria-invalid={!!fieldErrors.confirmPassword}
                                        aria-describedby={fieldErrors.confirmPassword ? 'confirmPassword-error' : undefined}
                                    />
                                </Field>
                            </div>
                            <Field id="role" label="Account Role">
                                <Input id="role" 
                                    type="text"
                                    name="role"
                                    required
                                    value={role}
                                    readOnly
                                    className="bg-gray-100 text-blue-400"
                                 />
                                
                            </Field>
                            {status === 'error' && errorMessage && (
                                <p role="alert" className="flex items-center gap-2 rounded-lg bg-destructive/10 px-3 py-2 text-sm text-destructive">
                                    <AlertCircle className="size-4 shrink-0" />
                                    {errorMessage}
                                </p>
                            )}
                        </CardContent>
                        <CardFooter className="justify-end">
                            <Button type="submit" size="lg" disabled={isSubmitting}>
                                {isSubmitting && <Loader2 className="size-4 animate-spin" />}
                                {isSubmitting ? 'Creating tenant...' : 'Create tenant'}
                            </Button>
                        </CardFooter>
                    </form>
        </>
        
    )
}


