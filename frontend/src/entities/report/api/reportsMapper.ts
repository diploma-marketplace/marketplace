import { http } from '@/shared/api/http';
import { fetchUsers } from '@/entities/users/api/userApi';
import type { AdminUser } from '@/entities/users/model/types';
import type { ReportItem, ReportReason, ReportStatus, ReportTargetType } from '../model/types';

export interface ReportDto {
    id: number;
    reporterId: number;
    reporterEmail: string;
    targetType: 'Product' | 'Review' | 'User';
    targetId: number;
    reason: string;
    description: string | null;
    status: ReportStatus;
    moderatorNote: string | null;
    createdAt: string;
    resolvedAt: string | null;
}

async function fetchAllUsers(): Promise<Map<number, AdminUser>> {
    const users = new Map<number, AdminUser>();
    for (let page = 1; ; page++) {
        const result = await fetchUsers({ page, pageSize: 100 });
        result.items.forEach((u) => users.set(u.id, u));
        if (result.items.length === 0 || page * 100 >= result.totalCount) return users;
    }
}

async function fetchProductTitles(dtos: ReportDto[]): Promise<Map<number, string>> {
    const ids = [...new Set(dtos.filter((d) => d.targetType === 'Product').map((d) => d.targetId))];
    const titles = new Map<number, string>();
    await Promise.all(
        ids.map(async (id) => {
            try {
                const product = await http<{ title: string }>(`/products/${id}`);
                titles.set(id, product.title);
            } catch {
                // deleted or hidden product: the fallback title is used
            }
        }),
    );
    return titles;
}

export async function toReportItems(dtos: ReportDto[]): Promise<ReportItem[]> {
    const [users, titles] = await Promise.all([fetchAllUsers(), fetchProductTitles(dtos)]);

    return dtos.map((dto) => {
        const reporter = users.get(dto.reporterId);
        const targetTitle =
            dto.targetType === 'Product' ? titles.get(dto.targetId)
                : dto.targetType === 'User' ? users.get(dto.targetId)?.fullName
                    : undefined;

        return {
            id: dto.id,
            status: dto.status,
            reason: dto.reason as ReportReason,
            description: dto.description,
            createdAt: dto.createdAt,
            updatedAt: dto.resolvedAt,
            moderatorNote: dto.moderatorNote ?? '',
            reporter: {
                id: dto.reporterId,
                fullName: reporter?.fullName ?? dto.reporterEmail,
                email: dto.reporterEmail,
                statusType: reporter?.role,
            },
            target: {
                id: dto.targetId,
                type: dto.targetType.toLowerCase() as ReportTargetType,
                title: targetTitle ?? `${dto.targetType} #${dto.targetId}`,
                url: dto.targetType === 'Product' ? `/products/${dto.targetId}` : undefined,
            },
        };
    });
}