import { ApiError } from '@/api/common/apiError';
import type { TenantSetupRequestInput } from '@/types/tenantRequest';

type SetupField = 'ownerName' | 'tenantUsername' | 'email' | 'password' | 'confirmPassword';
export type SetupFieldErrors = Partial<Record<SetupField, string>>;

/** Quick feedback only: the API validates everything again (TenantSetupRequestValidator). */
export function validateSetup(input: TenantSetupRequestInput): SetupFieldErrors {
    const errors: SetupFieldErrors = {};
    const ownerName = input.ownerName ?? '';
    const username = input.tenantUsername ?? '';
    const password = input.password ?? '';

    if (!ownerName.trim()) errors.ownerName = 'Owner name is required.';
    else if (ownerName.length > 100) errors.ownerName = 'Owner name cannot exceed 100 characters.';

    if (username.length < 3 || username.length > 100) errors.tenantUsername = 'Username must be between 3 and 100 characters long.';
    else if (!/^[a-zA-Z0-9._-]+$/.test(username)) errors.tenantUsername = "Only letters, numbers, '.', '-' and '_' are allowed.";

    if (password.length < 12 || password.length > 128) errors.password = 'Password must be between 12 and 128 characters long.';

    if (password !== input.confirmPassword) errors.confirmPassword = 'Passwords do not match.';

    return errors;
}

const FIELD_BY_API_NAME: Record<string, SetupField> = {
    OwnerName: 'ownerName',
    TenantUsername: 'tenantUsername',
    Password: 'password',
    ConfirmPassword: 'confirmPassword',
};

/** Splits a failed setup into messages for the form fields and one general message for the rest. */
export function toSetupErrors(error: unknown): { fields: SetupFieldErrors; message: string | null } {
    if (!(error instanceof ApiError)) {
        return { fields: {}, message: 'We could not set up your tenant. Please try again later.' };
    }

    if (error.status === 401) {
        // Also an inactive account: the API does not say which one.
        return { fields: { password: 'We could not verify your account with this password.' }, message: null };
    }

    if (error.status === 429) {
        return { fields: {}, message: 'Too many attempts. Please wait a minute and try again.' };
    }

    if (error.status === 409) {
        switch (error.field) {
            case 'username':
                return { fields: { tenantUsername: 'This username is already taken.' }, message: null };
            case 'email':
                // The form depends on whether the owner has an account, and that changed after the page was loaded.
                return {
                    fields: { email: 'The account for this email has changed since this page was opened. Please open the invitation link again.' },
                    message: null,
                };
            case 'slug':
                // The owner cannot change the slug, so this is not a field error.
                return { fields: {}, message: 'A tenant with this slug already exists. Please contact us.' };
            case 'status':
                return { fields: {}, message: 'This tenant is already set up. You can sign in with your account.' };
        }
    }

    if (error.status === 422 && error.errors) {
        const fields: SetupFieldErrors = {};
        const others: string[] = [];
        for (const [name, messages] of Object.entries(error.errors)) {
            const field = FIELD_BY_API_NAME[name];
            if (field) fields[field] = messages.join(' ');
            else others.push(...messages);
        }
        return { fields, message: others.length > 0 ? others.join(' ') : null };
    }

    return { fields: {}, message: error.message };
}
