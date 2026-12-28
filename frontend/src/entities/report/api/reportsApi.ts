import { INITIAL_MOCK_REPORTS } from './reportsMock';
import type { ReportItem, ReportsFilter, ResolveReportPayload } from '../model/types';
import { request } from '@/shared/api';
import { toReportItems, type ReportDto } from './reportsMapper';
import {USE_MOCKS} from "@/shared/config/env.ts";

export interface ReportsSummary {
  total: number;
  pending: number;
  inReview: number;
  resolved: number;
  dismissed: number;
  isMock: boolean;
}

export type ReportApiTarget = 'Product' | 'Review' | 'User';

export interface CreateReportInput {
  targetType: ReportApiTarget;
  targetId: number;
  reason: string;
  description?: string;
}

export const createReport = (input: CreateReportInput) =>
    request<void>('/reports', { method: 'POST', body: input });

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
        item.moderatorNote,
      ]
          .join(' ')
          .toLowerCase();

      if (!haystack.includes(q)) return false;
    }
    return true;
  });
}

function updateMockReport(payload: ResolveReportPayload): ReportItem {
  let found: ReportItem | null = null;
  memoryMocks = memoryMocks.map((r) => {
    if (r.id !== payload.reportId) return r;
    found = {
      ...r,
      status: payload.status,
      moderatorNote: payload.moderatorNote ?? r.moderatorNote,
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
    if (USE_MOCKS) {
      return {items: applyFilters(memoryMocks, filter), isMock: true};
    }

    const status = filter?.status && filter.status !== 'all' ? `&status=${filter.status}` : '';
    const data = await request<{ items: ReportDto[] }>(`/admin/reports?pageSize=100${status}`);
    const items = await toReportItems(data.items);
    return {items: applyFilters(items, filter), isMock: false};
  },

  async getReportsSummary(): Promise<ReportsSummary> {
    const { items, isMock } = await this.getReports();
    return {
      total: items.length,
      pending: items.filter((r) => r.status === 'Pending').length,
      inReview: items.filter((r) => r.status === 'InReview').length,
      resolved: items.filter((r) => r.status === 'Resolved').length,
      dismissed: items.filter((r) => r.status === 'Dismissed').length,
      isMock,
    };
  },

  async resolveReport(payload: ResolveReportPayload): Promise<{ item: ReportItem; isMock: boolean }> {
    if (USE_MOCKS) {
      const updated = updateMockReport(payload);
      return {item: updated, isMock: true};
    }

    const dto = await request<ReportDto>(`/admin/reports/${payload.reportId}`, {
      method: 'PATCH',
      body: {status: payload.status, moderatorNote: payload.moderatorNote},
    });
    const [item] = await toReportItems([dto]);
    return {item, isMock: false};
  },
};