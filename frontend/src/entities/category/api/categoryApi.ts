import type { Category } from '../model/types';
import { http } from '@/shared/api/http.ts';
import { USE_MOCKS } from '@/shared/config/env';
import { mockFetchCategories } from './mockApi';

export async function fetchCategories(signal?: AbortSignal): Promise<Category[]> {
    if (USE_MOCKS) return mockFetchCategories(signal);
    return await http<Category[]>('/categories', { signal });
}