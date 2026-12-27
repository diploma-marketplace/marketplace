import {Drawer} from "@/shared/ui";
import {useUpdateUser} from "@/features/admin-users/model/useUpdateUser.ts";
import {mapUserError} from "@/features/admin-users/model/mapUserError.ts";
import {type AdminUser} from "@/entities/users";
import {useAuth} from "@/features/auth";
import type {UserChanges} from "@/features/admin-users/model/formValues.ts";
import {UserForm} from "@/features/admin-users/ui/UserForm.tsx";
import styles from './UserForm.module.css'

interface EditUserDrawerProps {
    user: AdminUser | null;
    onClose: () => void;
    onDeactivate: () => void;
}

export function EditUserDrawer({user, onClose, onDeactivate}: EditUserDrawerProps) {
    const update = useUpdateUser()
    const {session} = useAuth()

    const close = () => {
        if (update.isPending) return;
        update.reset();
        onClose();
    };

    const submit = async (changes: UserChanges, reason: string) => {
        if (!user) return null;
        try {
            await update.mutateAsync({ id: user.id, ...changes, reason });
            update.reset();
            close();
            return null;
        } catch (error) {
            return mapUserError(error);
        }
    };

    return (
        <Drawer open={user !== null} onClose={close} title="Edit user">
            <p className={styles.subtitle}>Manage account permissions and access</p>
            {user && (
                <div>
                    <div className={styles.note}>
                        <p className={styles.noteTitle}>{user.fullName}</p>
                        <p className={styles.noteText}>{user.email}</p>
                    </div>

                    <UserForm
                        key={user.id}
                        user={user}
                        isSelf={user.id === session?.userId}
                        onSubmit={submit}
                        onCancel={close}
                        onDeactivate={onDeactivate}
                    />
                </div>
            )}
        </Drawer>
    )
}