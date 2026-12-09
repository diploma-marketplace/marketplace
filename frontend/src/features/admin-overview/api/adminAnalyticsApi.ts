import { request } from '@/shared/api';

export interface PlatformAnalytics {
    totalUsersCount: number;
    totalVerifiedCompaniesCount: number;
    totalActiveProductsCount: number;
    totalOrdersCount: number;
    grossMerchandiseVolumeUah: number;
    platformCommissionRevenueUah: number;
    pendingVerificationsCount: number;
    pendingReportsCount: number;
}

export const adminAnalyticsApi = {
    get: (signal?: AbortSignal) => request<PlatformAnalytics>('/admin/analytics', { signal }),
};