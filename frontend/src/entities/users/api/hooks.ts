import type {UsersQuery} from "@/entities/users/model/types.ts";
import {useQuery} from "@tanstack/react-query";
import {fetchUsers} from "@/entities/users/api/userApi.ts";

export function useUsers(query: UsersQuery) {
    return useQuery({
        queryKey: ['users', query],
        queryFn: ({signal}) => fetchUsers(query, signal)
    })
}