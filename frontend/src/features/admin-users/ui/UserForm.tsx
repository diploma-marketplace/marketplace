import {type FormEvent, useEffect, useRef, useState} from "react";
import type {AccountStatus, AdminUser, UserRole} from "@/entities/users";
import {Button, Select, type SelectOption, Textarea} from "@/shared/ui";
import {
    type FormErrors,
    type UserChanges,
    type UserFormValues,
    LIMITS,
    getChanges,
    hasChanges,
    hasErrors,
    toFormValues,
    toReason,
    validate,
} from "@/features/admin-users/model/formValues.ts";
import type {MappedUserError} from "@/features/admin-users/model/mapUserError.ts";
import styles from "./UserForm.module.css";

const ROLE_LABELS: Record<UserRole, string> = {
    User: "Buyer",
    Company: "Seller",
    Admin: "Admin",
    Guest: "Guest",
};

const STATUS_LABELS: Record<AccountStatus, string> = {
    PendingContactVerification: "Pending verification",
    Active: "Active",
    TemporarilyBlocked: "Temporarily blocked",
    PermanentlyBlocked: "Permanently blocked",
    Deactivated: "Deactivated",
};

const ASSIGNABLE_ROLES: UserRole[] = ["User", "Company", "Admin"];
const ASSIGNABLE_STATUSES: AccountStatus[] = ["Active", "TemporarilyBlocked", "PermanentlyBlocked"];

function toOptions<T extends string>(values: T[], current: T, labels: Record<T, string>): SelectOption[] {
    const list = values.includes(current) ? values : [current, ...values];
    return list.map((v) => ({value: v, label: labels[v]}));
}

interface UserFormProps {
    user: AdminUser;
    isSelf: boolean;
    onSubmit: (changes: UserChanges, reason: string) => Promise<MappedUserError | null>;
    onCancel: () => void;
    onDeactivate: () => void;
}

export function UserForm({user, isSelf, onSubmit, onCancel, onDeactivate}: UserFormProps) {
    const [values, setValues] = useState<UserFormValues>(() => toFormValues(user));
    const [errors, setErrors] = useState<FormErrors>({});
    const [formError, setFormError] = useState<string | null>(null);
    const [isPending, setIsPending] = useState(false);
    const [attempt, setAttempt] = useState(0);
    const formRef = useRef<HTMLFormElement>(null);

    useEffect(() => {
        if (attempt === 0) return;
        formRef.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus();
    }, [attempt]);

    const roleOptions = toOptions(ASSIGNABLE_ROLES, user.role, ROLE_LABELS);
    const statusOptions = toOptions(ASSIGNABLE_STATUSES, user.accountStatus, STATUS_LABELS);

    const setRole = (role: UserRole) => {
        setValues((prev) => ({...prev, role}));
        setErrors((prev) => ({...prev, role: undefined}));
    };

    const setStatus = (status: AccountStatus) => {
        setValues((prev) => ({...prev, status}));
        setErrors((prev) => ({...prev, status: undefined}));
    };

    const setReason = (reason: string) => {
        setValues((prev) => ({...prev, reason}));
        setErrors((prev) => ({...prev, reason: undefined}));
    };

    const handleSubmit = async (event: FormEvent) => {
        event.preventDefault();
        if (isPending) return;

        const found = validate(values, user, isSelf);
        setFormError(null);
        setErrors(found);
        if (hasErrors(found)) {
            setAttempt((n) => n + 1);
            return;
        }

        const changes = getChanges(values, user);
        if (!hasChanges(changes)) {
            onCancel();
            return;
        }

        setIsPending(true);
        try {
            const result = await onSubmit(changes, toReason(values));
            if (result) {
                setErrors(result.fieldErrors);
                setFormError(result.formError);
                setAttempt((n) => n + 1);
            }
        } finally {
            setIsPending(false);
        }
    };

    return (
        <form ref={formRef} className={styles.form} onSubmit={handleSubmit} noValidate aria-busy={isPending}>
            <fieldset className={styles.fieldset} disabled={isPending}>
                {formError && <p className={styles.formError} role="alert">{formError}</p>}

                <Select label="Role" visibleLabel options={roleOptions} value={values.role}
                        error={errors.role} disabled={isSelf}
                        onChange={(e) => setRole(e.target.value as UserRole)} />
                <ul className={styles.roleMap}>
                    {ASSIGNABLE_ROLES.map((role) => (<li>{role}</li>))}
                </ul>

                <Select label="Status" visibleLabel options={statusOptions} value={values.status}
                        error={errors.status} disabled={isSelf}
                        onChange={(e) => setStatus(e.target.value as AccountStatus)} />

                <Textarea label="Reason *" visibleLabel rows={2}
                          placeholder="Explain why this account status/role is changing..."
                          maxLength={LIMITS.reasonMax} value={values.reason} error={errors.reason}
                          hint={`Required when changing role or status · ${LIMITS.reasonMin}–${LIMITS.reasonMax} characters`}
                          onChange={(e) => setReason(e.target.value)} />

                <div className={styles.note}>
                    <p className={styles.noteTitle}>Admins can't block themselves</p>
                    <p className={styles.noteText}>Status changes are recorded with your reason.</p>
                </div>

                <div className={styles.footer}>
                    {!isSelf && user.accountStatus !== "Deactivated" && (
                        <Button variant="danger" onClick={onDeactivate}>Deactivate account</Button>
                    )}
                    <div className={styles.actions}>
                        <Button variant="ghost" onClick={onCancel}>Cancel</Button>
                        <Button variant="primary" type="submit" disabled={isPending}>
                            {isPending ? "Saving..." : "Save changes"}
                        </Button>
                    </div>
                </div>
            </fieldset>
        </form>
    );
}