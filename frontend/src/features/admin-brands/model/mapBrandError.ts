import { ApiError } from '@/shared/api';
import type { FormErrors } from './formValues.ts';

export interface MappedBrandError {
    formError: string | null;
    fieldErrors: FormErrors;
}

const FIELD_BY_SERVER_KEY: Record<string, 'name' | 'slug' | 'logoUrl'> = {
    name: 'name',
    slug: 'slug',
    logoUrl: 'logoUrl',
};

export function mapBrandError(error: unknown): MappedBrandError {
    if (!(error instanceof ApiError)) {
        return { formError: 'Something went wrong. Try again.', fieldErrors: {} };
    }
    if (error.status === 401) return { formError: 'Your session has expired. Log in again.', fieldErrors: {} };
    if (error.status === 403) return { formError: "You don't have permission to do this.", fieldErrors: {} };
    if (error.code === 'BRAND_SLUG_TAKEN') {
        return { formError: null, fieldErrors: { slug: 'This slug is already used by another brand.' } };
    }
    if (error.code === 'INVALID_LOGO_URL' || error.code === 'INVALID_LOGO_URL') {
        return { formError: null, fieldErrors: { logoUrl: error.message } };
    }

    const fieldErrors: FormErrors = {};
    const unplaced: string[] = [];

    for (const [key, messages] of Object.entries(error.fieldErrors)) {
        const field = FIELD_BY_SERVER_KEY[key.toLowerCase()];
        if (field && messages[0]) fieldErrors[field] = messages[0];
        else unplaced.push(...messages);
    }

    const hasFieldErrors = Object.keys(fieldErrors).length > 0;
    return {
        formError: unplaced.length > 0 ? unplaced.join(' ') : hasFieldErrors ? null : error.message,
        fieldErrors,
    };
}