import { http } from '@/shared/api/http.ts';
import { request } from '@/shared/api';
import { USE_MOCKS } from '@/shared/config/env';
import type { AttributeInput, CategoryAttribute } from '../model/types';
import {
    mockCreateAttribute,
    mockDeleteAttribute,
    mockFetchAttributes,
    mockUpdateAttribute,
} from './mockApi';

export const toAttributeBody = (a: AttributeInput) => ({
    name: a.name,
    unit: a.unit,
    dataType: a.dataType,
    allowedValues: a.allowedValues,
    isFilterable: a.isFilterable,
    isComparable: a.isComparable,
    isRequired: a.isRequired,
});

export async function fetchCategoryAttributes(categoryId: number, signal?: AbortSignal): Promise<CategoryAttribute[]> {
    if (USE_MOCKS) return mockFetchAttributes(categoryId, signal);
    return http<CategoryAttribute[]>(`/categories/${categoryId}/attributes`, { signal });
}

export function createCategoryAttribute(categoryId: number, input: AttributeInput): Promise<CategoryAttribute> {
    if (USE_MOCKS) return mockCreateAttribute(categoryId, input);
    return request<CategoryAttribute>(`/categories/${categoryId}/attributes`, {
        method: 'POST',
        body: toAttributeBody(input),
    });
}

export function updateCategoryAttribute(
    categoryId: number,
    attributeId: number,
    input: AttributeInput,
): Promise<CategoryAttribute> {
    if (USE_MOCKS) return mockUpdateAttribute(categoryId, attributeId, input);
    return request<CategoryAttribute>(`/categories/${categoryId}/attributes/${attributeId}`, {
        method: 'PUT',
        body: toAttributeBody(input),
    });
}

export function deleteCategoryAttribute(categoryId: number, attributeId: number): Promise<void> {
    if (USE_MOCKS) return mockDeleteAttribute(categoryId, attributeId);
    return request<void>(`/categories/${categoryId}/attributes/${attributeId}`, { method: 'DELETE' });
}