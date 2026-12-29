import type {
    AdminUser,
    UpdateUserRoleInput,
    UpdateUserStatusInput,
    UsersPage,
    UsersQuery
} from "@/entities/users/model/types.ts";
import {http} from "@/shared/api/http.ts";
import {request} from "@/shared/api";
import {USE_MOCKS} from "@/shared/config/env.ts";
import {
    mockDeleteUser,
    mockFetchUsers,
    mockUpdateUserRole,
    mockUpdateUserStatus
} from "@/entities/users/api/mockApi.ts";

interface PagedDto<T> {
    items: T[];
    page: number;
    pageSize: number;
    totalCount: number;
}

function toApiParams(q: UsersQuery): URLSearchParams {
    const u = new URLSearchParams();
    if (q.search) u.set('search', q.search);
    if (q.role) u.set('role', q.role);
    if (q.status) u.set('status', q.status);
    u.set('page', String(q.page));
    u.set('pageSize', String(q.pageSize));
    return u;
}

export async function fetchUsers(q: UsersQuery, signal?: AbortSignal): Promise<UsersPage> {
    if (USE_MOCKS) return mockFetchUsers(q, signal);
    const r = await http<PagedDto<AdminUser>>(`/admin/users?${toApiParams(q)}`, {
        signal,
    });
    return { items: r.items, totalCount: r.totalCount, page: r.page, pageSize: r.pageSize };
}

export function updateUserRole(id: number, input: UpdateUserRoleInput): Promise<AdminUser> {
    if (USE_MOCKS) return mockUpdateUserRole(id, input)
    return request<AdminUser>(`/admin/users/${id}/role`, {method: "PATCH", body: input})
}

export function updateUserStatus(id: number, input: UpdateUserStatusInput): Promise<AdminUser> {
    if (USE_MOCKS) return mockUpdateUserStatus(id, input)
    return request<AdminUser>(`/admin/users/${id}/status`, {method: "PATCH", body: input})
}

export function deleteUser(id: number): Promise<void> {
    if (USE_MOCKS) return mockDeleteUser(id)
    return request<void>(`/admin/users/${id}`, {method: "DELETE"})
}

export function deactivateMe(): Promise<void> {
    return request<void>('/users/me', {method: "DELETE"})
}