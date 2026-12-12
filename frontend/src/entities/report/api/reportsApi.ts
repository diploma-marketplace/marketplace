import { INITIAL_MOCK_REPORTS } from './reportsMock';
import type { ReportItem, ReportsFilter, ResolveReportPayload } from '../model/types';

export interface ReportsSummary {
  total: number;
  pending: number;
  inReview: number;
  resolved: number;
  dismissed: number;
  isMock: boolean;
}

const API_BASE_URL = (import.meta.env.VITE_API_URL as string | undefined)?.replace(/\/+$/, '') || '';
const FORCE_MOCK = true;
const ALLOW_FALLBACK_MOCK = true;
let memoryMocks: ReportItem[] = [...INITIAL_MOCK_REPORTS];

function applyFilters(items: ReportItem[], filter?: ReportsFilter): ReportItem[] {
  if (!filter) return items;

  return items.filter((item) => {
    if (filter.status && filter.status !== 'all' && item.status !== filter.status) {
      return false;
    }
    if (filter.targetType && filter.targetType !== 'all' && item.target.type !== filter.targetType) {
      return false;
    }
    if (filter.reason && filter.reason !== 'all' && item.reason !== filter.reason) {
      return false;
    }
    if (filter.search && filter.search.trim() !== '') {
      const q = filter.search.trim().toLowerCase();
      const haystack = [
        String(item.id),
        item.target.title,
        item.reporter.fullName,
        item.reporter.email ?? '',
        item.description ?? '',
        item.moderatorNote ?? '',
      ]
          .join(' ')
          .toLowerCase();

      if (!haystack.includes(q)) return false;
    }
    return true;
  });
}

function buildQuery(filter?: ReportsFilter): string {
  if (!filter) return '';
  const params = new URLSearchParams();
  if (filter.search?.trim()) params.set('search', filter.search.trim());
  if (filter.status && filter.status !== 'all') params.set('status', filter.status);
  if (filter.targetType && filter.targetType !== 'all') params.set('targetType', filter.targetType);
  if (filter.reason && filter.reason !== 'all') params.set('reason', filter.reason);
  const qs = params.toString();
  return qs ? `?${qs}` : '';
}

function updateMockReport(payload: ResolveReportPayload): ReportItem {
  let found: ReportItem | null = null;
  memoryMocks = memoryMocks.map((r) => {
    if (r.id !== payload.reportId) return r;
    found = {
      ...r,
      status: payload.status,
      moderatorNote: payload.moderatorNote ?? r.moderatorNote ?? null,
      updatedAt: new Date().toISOString(),
    };
    return found;
  });

  if (!found) {
    throw new Error(`Report #${payload.reportId} not found`);
  }
  return found;
}

export const reportsApi = {
  async getReports(filter?: ReportsFilter): Promise<{ items: ReportItem[]; isMock: boolean }> {
    if (FORCE_MOCK) {
      return { items: applyFilters(memoryMocks, filter), isMock: true };
    }

    try {
      const res = await fetch(`${API_BASE_URL}/api/admin/reports${buildQuery(filter)}`, {
        method: 'GET',
        credentials: 'include',
        headers: { Accept: 'application/json' },
      });

      if (!res.ok) {
        throw new Error(`HTTP ${res.status}`);
      }

      const data = await res.json();
      const rawList: ReportItem[] = Array.isArray(data) ? data : (data.items ?? []);
      return { items: applyFilters(rawList, filter), isMock: false };
    } catch (err) {
      if (ALLOW_FALLBACK_MOCK) {
        return { items: applyFilters(memoryMocks, filter), isMock: true };
      }
      throw err;
    }
  },

  async getReportsSummary(): Promise<ReportsSummary> {
    const { items, isMock } = await this.getReports();
    return {
      total: items.length,
      pending: items.filter((r) => r.status === 'pending').length,
      inReview: items.filter((r) => r.status === 'in_review').length,
      resolved: items.filter((r) => r.status === 'resolved').length,
      dismissed: items.filter((r) => r.status === 'dismissed').length,
      isMock,
    };
  },

  async resolveReport(payload: ResolveReportPayload): Promise<{ item: ReportItem; isMock: boolean }> {
    if (FORCE_MOCK) {
      const updated = updateMockReport(payload);
      return { item: updated, isMock: true };
    }

    try {
      const res = await fetch(`${API_BASE_URL}/api/admin/reports/${payload.reportId}/resolve`, {
        method: 'POST',
        credentials: 'include',
        headers: {
          'Content-Type': 'application/json',
          Accept: 'application/json',
        },
        body: JSON.stringify(payload),
      });

      if (!res.ok) {
        throw new Error(`HTTP ${res.status}`);
      }

      const item: ReportItem = await res.json();
      return { item, isMock: false };
    } catch (err) {
      if (ALLOW_FALLBACK_MOCK) {
        const updated = updateMockReport(payload);
        return { item: updated, isMock: true };
      }
      throw err;
    }
  },
};