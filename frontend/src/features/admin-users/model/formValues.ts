import type { AccountStatus, AdminUser, UserRole } from '@/entities/users';

export const LIMITS = {
    reasonMin: 3,
    reasonMax: 500,
} as const;

export interface UserFormValues {
    role: UserRole;
    status: AccountStatus;
    reason: string;
}

export function toFormValues(user: AdminUser): UserFormValues {
    return {
        role: user.role,
        status: user.accountStatus,
        reason: '',
    };
}

export interface FormErrors {
    role?: string;
    status?: string;
    reason?: string;
}

export function validateReason(reason: string): string | undefined {
    const trimmed = reason.trim();
    if (trimmed.length < LIMITS.reasonMin || trimmed.length > LIMITS.reasonMax) {
        return `Enter a reason of ${LIMITS.reasonMin}–${LIMITS.reasonMax} characters.`;
    }
    return undefined;
}

export interface UserChanges {
    role?: UserRole;
    status?: AccountStatus;
}

export function getChanges(values: UserFormValues, user: AdminUser): UserChanges {
    const changes: UserChanges = {};
    if (values.role !== user.role) changes.role = values.role;
    if (values.status !== user.accountStatus) changes.status = values.status;
    return changes;
}

export const hasChanges = (changes: UserChanges) =>
    changes.role !== undefined || changes.status !== undefined;

export function validate(values: UserFormValues, user: AdminUser, isSelf: boolean): FormErrors {
    const errors: FormErrors = {};
    const changes = getChanges(values, user);

    if (isSelf && changes.status && changes.status !== 'Active') {
        errors.status = "Admins can't block or deactivate themselves.";
    }
    if (isSelf && changes.role && changes.role !== 'Admin') {
        errors.role = "Admins can't revoke their own Admin role.";
    }
    if (hasChanges(changes)) {
        const reason = validateReason(values.reason);
        if (reason) errors.reason = reason;
    }
    return errors;
}

export const hasErrors = (errors: FormErrors) => Object.values(errors).some((v) => v !== undefined);

export const toReason = (values: UserFormValues) => values.reason.trim();