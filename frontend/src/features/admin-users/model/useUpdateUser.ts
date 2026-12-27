import {useMutation} from "@tanstack/react-query";
import type {AccountStatus, AdminUser, UserRole} from "@/entities/users";
import {updateUserRole, updateUserStatus} from "@/entities/users/api/userApi.ts";
import {useInvalidateUsers} from "@/features/admin-users/model/useInvalidateUsers.ts";

interface UpdateUserVariables{
    id: number;
    role?: UserRole;
    status?: AccountStatus;
    reason: string
}

export function useUpdateUser() {
    const invalidate = useInvalidateUsers();

    return useMutation({
        mutationFn: async ({id, role, status, reason}: UpdateUserVariables) => {
            let user: AdminUser | undefined;
            if(role) user = await updateUserRole(id, {role, reason})
            if(status) user = await updateUserStatus(id, {status, reason})
            return user
        },
        onSettled: () => invalidate()
    });
}