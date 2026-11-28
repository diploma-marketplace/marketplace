import {ApiError} from '@/shared/api';

export function mapPasswordError(error: unknown): string {
    if (!(error instanceof ApiError)) return "Something went wrong. Try again.";
    if (error.status === 401) return "Your session expired. Log in again.";
    const messages = error.fieldErrors.password;
    return messages?.length ? messages.join(' '): error.message;
}