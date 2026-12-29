import { useState } from 'react';
import { useNavigate } from 'react-router';
import { AlertCircle, Loader2 } from 'lucide-react';
import type { AcceptedInvitation } from '@/api/tenantInvitations/tenantInvitations';
import { Button } from '@/components/ui/button';
import { CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { useSetupTenant } from '../hooks/useSetupTenant';
import { Field } from './Field';
import { toSetupErrors, type SetupFieldErrors } from './tenantSetupErrors';

/** Setup form for an owner who already has an account (Feature 0006): only its current password is asked for. */
export function ExistingOwnerSetupForm({ code, invitation }: { code: string, invitation: AcceptedInvitation }) {
    const navigate = useNavigate();
    const { setupExistingOwnerTenant } = useSetupTenant();
    const [password, setPassword] = useState('');
    const [isSubmitting, setIsSubmitting] = useState(false);
    const [errorMessage, setErrorMessage] = useState<string | null>(null);
    const [fieldErrors, setFieldErrors] = useState<SetupFieldErrors>({});

    async function handleSubmit(e: React.SubmitEvent) {
        e.preventDefault();
        setFieldErrors({});
        setErrorMessage(null);
        setIsSubmitting(true);
        try {
            const result = await setupExistingOwnerTenant({ code, password });
            navigate('/provisioning/complete', { state: result, replace: true });
        } catch (error) {
            const { fields, message } = toSetupErrors(error);
            setFieldErrors(fields);
            setErrorMessage(message);
            setIsSubmitting(false);
        }
    }

    return (
        <>
            <CardHeader>
                <CardTitle>Tenant set up</CardTitle>
                <CardDescription>
                    You already have an account with this email. Enter its password to set up the new tenant.
                </CardDescription>
            </CardHeader>
            <form onSubmit={handleSubmit} className="contents" aria-label="Existing owner setup form">
                <CardContent className="flex flex-col gap-5">
                    <div className="grid gap-4 md:grid-cols-2">
                        <Field id="tenantName" label="Tenant Name">
                            <Input id="tenantName" type="text" value={invitation.tenantName} readOnly className="bg-gray-100" />
                        </Field>
                        <Field id="slug" label="Slug">
                            <Input id="slug" type="text" value={invitation.slug} readOnly className="bg-gray-100" />
                        </Field>
                    </div>
                    <Field id="email" label="Email" error={fieldErrors.email}>
                        <Input id="email"
                            type="email"
                            value={invitation.ownerEmail}
                            readOnly
                            autoComplete="username"
                            aria-invalid={!!fieldErrors.email}
                            aria-describedby={fieldErrors.email ? 'email-error' : undefined}
                            className="bg-gray-100"
                        />
                    </Field>
                    <Field id="password" label="Password" error={fieldErrors.password}>
                        <Input id="password"
                            type="password"
                            name="password"
                            placeholder="Enter your current password"
                            autoComplete="current-password"
                            required
                            value={password}
                            onChange={(e) => { setPassword(e.target.value)} }
                            aria-invalid={!!fieldErrors.password}
                            aria-describedby={fieldErrors.password ? 'password-error' : undefined}
                        />
                    </Field>
                    <Field id="role" label="Account Role">
                        <Input id="role" type="text" value="Admin" readOnly className="bg-gray-100 text-blue-400" />
                    </Field>
                    {errorMessage && (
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
    );
}
