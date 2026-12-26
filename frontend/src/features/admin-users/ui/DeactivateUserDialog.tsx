import type {AdminUser} from "@/entities/users";
import {ConfirmDialog, Textarea} from "@/shared/ui";
import {useUpdateUser} from "@/features/admin-users/model/useUpdateUser.ts";
import {mapUserError} from "@/features/admin-users/model/mapUserError.ts";
import {LIMITS, validateReason} from "@/features/admin-users/model/formValues.ts";
import {useState} from "react";

interface DeactivateUserDialogProps {
    user: AdminUser | null;
    open: boolean;
    onClose: () => void;
    onDeactivated?: () => void;
}

export function DeactivateUserDialog({user, open, onClose, onDeactivated}: DeactivateUserDialogProps) {
    const deactivate = useUpdateUser();
    const [reason, setReason] = useState("");
    const [touched, setTouched] = useState(false);

    const reasonError = validateReason(reason);

    const close = () => {
        if (deactivate.isPending) return;
        setReason("");
        setTouched(false);
        deactivate.reset();
        onClose();
    };

    const confirm = () => {
        if (!user) return;
        setTouched(true);
        if (reasonError) return;
        deactivate.mutate(
            {id: user.id, status: "Deactivated", reason: reason.trim()},
            {onSuccess: () => {onDeactivated?.(); close();}},
        );
    };

    return(
        <ConfirmDialog
            open={user !== null && open}
            title="Deactivate user?"
            description={`Deactivate ${user?.fullName ?? ''}'s account? This changes the account status to Deactivated.`}
            confirmLabel="Deactivate" cancelLabel="Keep active" tone="danger"
            isPending={deactivate.isPending}
            error={deactivate.error ? mapUserError(deactivate.error).formError ?? undefined : undefined}
            onClose={close}
            onConfirm={confirm}
            variant='form'
        >
            <Textarea label="Reason *" visibleLabel rows={4}
                      placeholder="Explain the reason for deactivation..."
                      maxLength={LIMITS.reasonMax} value={reason}
                      error={touched ? reasonError : undefined}
                      hint={`Required · ${LIMITS.reasonMin}–${LIMITS.reasonMax} characters`}
                      onChange={(e) => setReason(e.target.value)} />
        </ConfirmDialog>
    )
}