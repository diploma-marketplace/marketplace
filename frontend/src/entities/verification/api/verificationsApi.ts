import { INITIAL_MOCK_VERIFICATIONS } from './verificationsMock';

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

const API_BASE_URL =
  (import.meta.env.VITE_API_URL as string | undefined)?.replace(/\/+$/, '') || '';
const FORCE_MOCK = import.meta.env.VITE_USE_MOCK_VERIFICATIONS === 'true' || true;
const ALLOW_FALLBACK_MOCK = import.meta.env.VITE_USE_MOCK_VERIFICATIONS !== 'false';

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

function buildQuery(filter?: VerificationsFilter): string {
  if (!filter) return '';
  const params = new URLSearchParams();

  if (filter.search?.trim()) params.set('search', filter.search.trim());
  if (filter.type && filter.type !== 'all') params.set('type', filter.type);
  if (filter.status && filter.status !== 'all') params.set('status', filter.status);
  if (filter.page) params.set('page', String(filter.page));
  if (filter.pageSize) params.set('pageSize', String(filter.pageSize));

  const qs = params.toString();
  return qs ? `?${qs}` : '';
}

async function parseError(res: Response): Promise<string> {
  try {
    const data = await res.json();
    if (typeof data?.message === 'string' && data.message) return data.message;
    if (typeof data?.title === 'string' && data.title) return data.title;
  } catch {
    // ignore non-JSON body
  }
  return `HTTP ${res.status}`;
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
    if (FORCE_MOCK) {
      const filtered = applyFilters(memoryMocks, filter);
      return { ...paginate(filtered, filter), isMock: true };
    }

    try {
      const res = await fetch(
        `${API_BASE_URL}/api/admin/verifications${buildQuery(filter)}`,
        {
          method: 'GET',
          credentials: 'include',
          headers: { Accept: 'application/json' },
        }
      );

      if (!res.ok) {
        throw new Error(await parseError(res));
      }

      const data = await res.json();
      const rawList: VerificationItem[] = Array.isArray(data)
        ? data
        : Array.isArray(data?.items)
          ? data.items
          : [];
      const filtered = applyFilters(rawList, filter);
      const paged = paginate(filtered, filter);

      return {
        items: paged.items,
        totalCount: typeof data?.totalCount === 'number' ? data.totalCount : paged.totalCount,
        isMock: false,
      };
    } catch (err) {
      if (ALLOW_FALLBACK_MOCK) {
        const filtered = applyFilters(memoryMocks, filter);
        return { ...paginate(filtered, filter), isMock: true };
      }
      throw err;
    }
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
    if (FORCE_MOCK) {
      return updateMockVerification(payload);
    }

    try {
      const res = await fetch(
        `${API_BASE_URL}/api/admin/verifications/${payload.verificationId}/review`,
        {
          method: 'POST',
          credentials: 'include',
          headers: {
            'Content-Type': 'application/json',
            Accept: 'application/json',
          },
          body: JSON.stringify(payload),
        }
      );

      if (!res.ok) {
        throw new Error(await parseError(res));
      }

      return res.json();
    } catch (err) {
      if (ALLOW_FALLBACK_MOCK) {
        return updateMockVerification(payload);
      }
      throw err;
    }
  },
};