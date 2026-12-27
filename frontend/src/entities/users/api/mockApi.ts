import type {
    UpdateUserRoleInput,
    UpdateUserStatusInput,
    UsersPage,
    UsersQuery
} from "@/entities/users/model/types.ts";
import {mockUsers} from "@/entities/users/model/mocks.ts";

function delay(ms: number, signal?: AbortSignal) {
    return new Promise<void>((resolve, reject) => {
        const id = window.setTimeout(resolve, ms);
        signal?.addEventListener('abort', () => {
            window.clearTimeout(id);
            reject(signal.reason);
        });
    });
}

export async function mockFetchUsers(
    q: UsersQuery,
    signal?: AbortSignal,
): Promise<UsersPage> {
    await delay(300, signal);
    const search = q.search?.trim().toLowerCase();
    const items = mockUsers.filter((u) => {
        if (q.role && u.role !== q.role) return false;
        if (q.status && u.accountStatus !== q.status) return false;
        if (search) {
            const haystack = [u.fullName, u.email, u.companyName ?? ''].join(' ').toLowerCase();
            if (!haystack.includes(search)) return false;
        }
        return true;
    });
    const start = (q.page - 1) * q.pageSize;
    return {
        items: items.slice(start, start + q.pageSize),
        totalCount: items.length,
        page: q.page,
        pageSize: q.pageSize,
    };
}

export async function mockUpdateUserRole(id: number, input: UpdateUserRoleInput) {
    await delay(300);
    const i = mockUsers.findIndex((u) => u.id === id);
    if (i === -1) throw new Error('HTTP 404');
    mockUsers[i] = { ...mockUsers[i], role: input.role };
    return structuredClone(mockUsers[i]);
}

export async function mockUpdateUserStatus(id: number, input: UpdateUserStatusInput) {
    await delay(300);
    const i = mockUsers.findIndex((u) => u.id === id);
    if (i === -1) throw new Error('HTTP 404');
    mockUsers[i] = { ...mockUsers[i], accountStatus: input.status };
    return structuredClone(mockUsers[i]);
}

export async function mockDeleteUser(id: number) {
    await delay(300);
    const i = mockUsers.findIndex((u) => u.id === id);
    if (i === -1) throw new Error('HTTP 404');
    mockUsers.splice(i, 1);
}