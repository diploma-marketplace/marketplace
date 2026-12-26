import { INITIAL_MOCK_VERIFICATIONS } from './verificationsMock';
import {USE_MOCKS} from "@/shared/config/env.ts";
import {request} from "@/shared/api";

export type VerificationType = 'fop' | 'company';
export type VerificationStatus = 'pending' | 'approved' | 'rejected';

export interface VerificationItem {
  id: number;
  applicationCode: string;
  applicant: string;
  type: VerificationType;
  taxCode: string;
  address: string;
  submittedAt: string;
  status: VerificationStatus;
  reviewerComment?: string | null;
  reviewedAt?: string | null;
}

export interface VerificationsFilter {
  search?: string;
  type?: VerificationType | 'all';
  status?: VerificationStatus | 'all';
  page?: number;
  pageSize?: number;
}

export interface VerificationsResponse {
  items: VerificationItem[];
  totalCount?: number;
  isMock?: boolean;
}

export interface VerificationsSummary {
  total: number;
  pending: number;
  approved: number;
  rejected: number;
  isMock: boolean;
}

export interface ReviewVerificationPayload {
  verificationId: number;
  decision: Extract<VerificationStatus, 'approved' | 'rejected'>;
  reviewerComment?: string;
}

let memoryMocks: VerificationItem[] = [...INITIAL_MOCK_VERIFICATIONS];

function applyFilters(
  items: VerificationItem[],
  filter?: VerificationsFilter
): VerificationItem[] {
  if (!filter) return items;

  return items.filter((item) => {
    if (filter.type && filter.type !== 'all' && item.type !== filter.type) {
      return false;
    }
    if (filter.status && filter.status !== 'all' && item.status !== filter.status) {
      return false;
    }
    if (filter.search && filter.search.trim() !== '') {
      const q = filter.search.trim().toLowerCase();
      const haystack = [
        String(item.id),
        item.applicationCode,
        item.applicant,
        item.taxCode,
        item.address,
      ]
        .join(' ')
        .toLowerCase();

      if (!haystack.includes(q)) return false;
    }
    return true;
  });
}

function paginate(
  items: VerificationItem[],
  filter?: VerificationsFilter
): VerificationsResponse {
  const totalCount = items.length;
  const page = filter?.page ?? 1;
  const pageSize = filter?.pageSize;

  if (!pageSize) {
    return { items, totalCount };
  }

  const start = (Math.max(1, page) - 1) * pageSize;
  return {
    items: items.slice(start, start + pageSize),
    totalCount,
  };
}

interface VerificationDto {
  verificationId: number;
  userId: number;
  legalEntityName: string;
  taxIdentificationCode: string;
  legalAddress: string;
  status: 'Pending' | 'Approved' | 'Rejected';
  reviewerComment: string | null;
  submittedAt: string;
}

function toItem(dto: VerificationDto): VerificationItem {
  return {
    id: dto.verificationId,
    applicationCode: `VR-${dto.verificationId}`,
    applicant: dto.legalEntityName,
    type: dto.taxIdentificationCode.length === 10 ? 'fop' : 'company',
    taxCode: dto.taxIdentificationCode,
    address: dto.legalAddress,
    submittedAt: dto.submittedAt,
    status: dto.status.toLowerCase() as VerificationStatus,
    reviewerComment: dto.reviewerComment,
  };
}

function updateMockVerification(payload: ReviewVerificationPayload): VerificationItem {
  let updated: VerificationItem | null = null;

  memoryMocks = memoryMocks.map((item) => {
    if (item.id !== payload.verificationId) return item;
    updated = {
      ...item,
      status: payload.decision,
      reviewerComment: payload.reviewerComment ?? item.reviewerComment ?? null,
      reviewedAt: new Date().toISOString(),
    };
    return updated;
  });

  if (!updated) {
    throw new Error(`Verification #${payload.verificationId} not found`);
  }

  return updated;
}

export const verificationsApi = {
  async getVerifications(filter?: VerificationsFilter): Promise<VerificationsResponse> {
    if (USE_MOCKS) {
      const filtered = applyFilters(memoryMocks, filter);
      return { ...paginate(filtered, filter), isMock: true };
    }

    const status =
        filter?.status && filter.status !== 'all'
            ? `&status=${filter.status[0].toUpperCase()}${filter.status.slice(1)}`
            : '';
    const data = await request<{ items: VerificationDto[] }>(
        `/admin/verifications?pageSize=100${status}`,
    );
    const filtered = applyFilters(data.items.map(toItem), filter);
    return { ...paginate(filtered, filter), isMock: false };
  },

  async getVerificationsSummary(): Promise<VerificationsSummary> {
    const { items, isMock } = await this.getVerifications();
    return {
      total: items.length,
      pending: items.filter((v) => v.status === 'pending').length,
      approved: items.filter((v) => v.status === 'approved').length,
      rejected: items.filter((v) => v.status === 'rejected').length,
      isMock: Boolean(isMock),
    };
  },

  async reviewVerification(payload: ReviewVerificationPayload): Promise<VerificationItem> {
    if (USE_MOCKS) {
      return updateMockVerification(payload);
    }

    const dto = await request<VerificationDto>(
        `/admin/verifications/${payload.verificationId}`,
        {
          method: 'PATCH',
          body: {
            status: payload.decision === 'approved' ? 'Approved' : 'Rejected',
            reviewerComment: payload.reviewerComment,
          },
        },
    );
    return toItem(dto);
  },
};