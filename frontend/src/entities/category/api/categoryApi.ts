import type {Category, CategoryInput} from '../model/types';
import { http } from '@/shared/api/http.ts';
import { USE_MOCKS } from '@/shared/config/env';
import {mockCreateCategory, mockDeleteCategory, mockFetchCategories, mockUpdateCategory} from './mockApi';
import {request} from "@/shared/api";

const toBody = (i: CategoryInput) => ({
    parentId: i.parentId,
    name: i.name,
    slug: i.slug,
})

export async function fetchCategories(signal?: AbortSignal): Promise<Category[]> {
    if (USE_MOCKS) return mockFetchCategories(signal);
    return await http<Category[]>('/categories', { signal });
}

export async function createCategory(input: CategoryInput): Promise<{id: number}> {
    if (USE_MOCKS) return mockCreateCategory(input);
    return request<{id: number}>('/categories', {method: 'POST', body: toBody(input)});
}

export function updateCategory(id: number, input: CategoryInput): Promise<{id: number}> {
    if (USE_MOCKS) return mockUpdateCategory(id, input);
    return request<{id: number}>(`/categories/${id}`, {method: "PUT", body: toBody(input)});
}

export function deleteCategory(id: number): Promise<void> {
    if (USE_MOCKS) return mockDeleteCategory(id);
    return request<void>(`/categories/${id}`, {method: "DELETE"});
}