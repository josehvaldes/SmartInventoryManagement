import { useState, type ReactNode } from 'react';
import { useTenantRequestRegistration } from '../hooks/useRequestTenantRegister';
import { AlertCircle, CheckCircle2, Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import type { TenantRequestInput } from '@/types/tenantRequest';

export function RequestTenantForm() {

    const [tenantName, setTenantName] = useState('');
    const [slug, setSlug] = useState('');
    const [ownerName, setOwnerName] = useState('');
    const [ownerEmail, setOwnerEmail] = useState('');
    const [phoneNumber, setPhoneNumber] = useState('');
    const [status, setStatus] = useState('');
    const { registerTenantRequest } = useTenantRequestRegistration();

    async function handleSubmit(e: React.SubmitEvent) {
        e.preventDefault();
        
        setStatus('submitting');
        // Handle form submission
        const requestData: TenantRequestInput = {
            tenantName,
            slug,
            ownerName,
            ownerEmail,
            phoneNumber,
        };
       
        try {
            const response = await registerTenantRequest(requestData);
            console.log(response); // Handle the response as needed
            setStatus('submitted');
        } catch (error) {
            console.error('Failed to register tenant:', error);
            setStatus('error');
        }        
    }

    const isSubmitting = status === 'submitting';

    return (
        <div className="mx-auto w-full max-w-xl px-4 py-10">
            <Card className="shadow-sm">
                <CardHeader>
                    <CardTitle className="text-xl">Request a Tenant</CardTitle>
                    <CardDescription>
                        Fill in the details below to request a new tenant workspace.
                    </CardDescription>
                </CardHeader>

                <form onSubmit={handleSubmit} className="contents" aria-label="Request Tenant Form">
                    <CardContent className="flex flex-col gap-5">
                        <Field id="tenantName" label="Tenant Name" hint="The display name of the organization.">
                            <Input
                                id="tenantName"
                                type="text"
                                placeholder="Acme Corp"
                                required
                                value={tenantName}
                                onChange={(e) => setTenantName(e.target.value)}
                            />
                        </Field>

                        <Field id="slug" label="Slug" hint="Short unique identifier used in URLs.">
                            <Input
                                id="slug"
                                type="text"
                                placeholder="acme-corp"
                                required
                                value={slug}
                                onChange={(e) => setSlug(e.target.value)}
                            />
                        </Field>

                        <div className="grid gap-5 sm:grid-cols-2">
                            <Field id="ownerName" label="Owner Name">
                                <Input
                                    id="ownerName"
                                    type="text"
                                    placeholder="Jane Doe"
                                    required
                                    value={ownerName}
                                    onChange={(e) => setOwnerName(e.target.value)}
                                />
                            </Field>

                            <Field id="ownerEmail" label="Owner Email">
                                <Input
                                    id="ownerEmail"
                                    type="email"
                                    placeholder="jane@acme.com"
                                    required
                                    value={ownerEmail}
                                    onChange={(e) => setOwnerEmail(e.target.value)}
                                />
                            </Field>
                        </div>

                        <Field id="phoneNumber" label="Tenant Phone">
                            <Input
                                id="phoneNumber"
                                type="tel"
                                placeholder="+1 555 123 4567"
                                required
                                value={phoneNumber}
                                onChange={(e) => setPhoneNumber(e.target.value)}
                            />
                        </Field>

                        {status === 'submitted' && (
                            <p role="status" className="flex items-center gap-2 rounded-lg bg-green-500/10 px-3 py-2 text-sm text-green-700 dark:text-green-400">
                                <CheckCircle2 className="size-4 shrink-0" />
                                Form submitted successfully!
                            </p>
                        )}
                        {status === 'error' && (
                            <p role="alert" className="flex items-center gap-2 rounded-lg bg-destructive/10 px-3 py-2 text-sm text-destructive">
                                <AlertCircle className="size-4 shrink-0" />
                                There was an error submitting the form.
                            </p>
                        )}
                    </CardContent>

                    <CardFooter className="justify-end">
                        <Button type="submit" size="lg" disabled={isSubmitting}>
                            {isSubmitting && <Loader2 className="size-4 animate-spin" />}
                            {isSubmitting ? 'Submitting...' : 'Request Tenant'}
                        </Button>
                    </CardFooter>
                </form>
            </Card>
        </div>
    );
}

function Field({ id, label, hint, children }: { id: string; label: string; hint?: string; children: ReactNode }) {
    return (
        <div className="flex flex-col gap-1.5">
            <label htmlFor={id} className="text-sm font-medium">{label}</label>
            {children}
            {hint && <p className="text-xs text-muted-foreground">{hint}</p>}
        </div>
    );
}

