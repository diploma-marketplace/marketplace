import {validatePassword} from '@/features/auth';

export interface PasswordValues{
    currentPassword: string;
    newPassword: string;
    confirmNewPassword: string;
}

export type PasswordErrors = Partial<Record<keyof PasswordValues, string>>

export const emptyPasswordValues: PasswordValues = {
    currentPassword: '',
    newPassword: '',
    confirmNewPassword: '',
}

export function validatePasswordChange(values: PasswordValues): PasswordErrors {
    const errors: PasswordErrors = {};

    if (!values.currentPassword) errors.currentPassword = 'Enter your current password.';

    const next = validatePassword(values.newPassword);
    if (next) errors.newPassword = next;

    if(!values.confirmNewPassword) errors.confirmNewPassword = 'Repeat the new password.';
    else if (values.confirmNewPassword !== values.newPassword) errors.confirmNewPassword = 'Passwords do not match.';

    return errors;
}