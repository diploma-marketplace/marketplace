export type UserRole = 'User' | 'Company' | 'Admin' | 'Guest';
export type AccountStatus = 'PendingContactVerification' | 'Active' | 'TemporarilyBlocked' | 'PermanentlyBlocked' | 'Deactivated'
export type VerificationStatus = 'NotSubmitted' | 'Pending' | 'Approved' | 'Rejected'

export interface AdminUser {
    id: number;
    email: string;
    fullName: string;
    companyName: string | null;
    role: UserRole;
    accountStatus: AccountStatus;
    verificationStatus: VerificationStatus;
    activeListingsCount: number;
    createdAt: string;
}

export interface UsersQuery {
    search?: string;
    role?: UserRole;
    status?: AccountStatus;
    page: number;
    pageSize: number;
}

export interface UsersPage {
    items: AdminUser[];
    totalCount: number;
    page: number;
    pageSize: number;
}

export interface UpdateUserStatusInput {
    status: AccountStatus;
    reason: string;
}

export interface UpdateUserRoleInput {
    role: UserRole;
    reason: string;
}