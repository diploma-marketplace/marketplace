import { ApiError } from '@/shared/api';
import type { FormErrors } from './formValues.ts';

export interface MappedProductError {
    formError: string | null;
    fieldErrors: FormErrors;
}

type FieldErrorKey = 'title' | 'description' | 'categoryId' | 'price' | 'stock' | 'photos';

const FIELD_BY_SERVER_KEY: Record<string, FieldErrorKey> = {
    title: 'title',
    description: 'description',
    categoryid: 'categoryId',
    priceuah: 'price',
    stockquantity: 'stock',
    imageurls: 'photos',
};

export function mapProductError(error: unknown): MappedProductError {
    if (!(error instanceof ApiError)) {
        return { formError: 'Something went wrong. Try again.', fieldErrors: {} };
    }
    if (error.status === 401) return { formError: 'Your session has expired. Log in again.', fieldErrors: {} };
    if (error.status === 403) return { formError: "You don't have permission to do this.", fieldErrors: {} };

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
