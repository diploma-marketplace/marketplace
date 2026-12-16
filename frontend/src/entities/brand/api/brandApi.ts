import type {Brand, BrandInput} from "@/entities/brand/model/types.ts";
import {request} from "@/shared/api";
import {http} from '@/shared/api/http';
import {USE_MOCKS} from "@/shared/config/env.ts";
import {mockCreateBrand, mockDeleteBrand, mockFetchBrands, mockUpdateBrand} from "@/entities/brand/api/mockApi.ts";

const toBody = (i: BrandInput) => ({
    name: i.name,
    slug: i.slug,
    logoUrl: i.logoUrl,

})

export async function fetchBrands(signal?: AbortSignal): Promise<Brand[]>{
    if (USE_MOCKS) return mockFetchBrands(signal)
    return await http<Brand[]>('/brands', {signal});
}

export async function createBrand(input: BrandInput): Promise<{id: number}> {
    if (USE_MOCKS) return mockCreateBrand(input);
    return request<{id: number}>('/brands', {method: 'POST', body: toBody(input)});
}

export function updateBrand(id: number, input: BrandInput): Promise<{id: number}> {
    if (USE_MOCKS) return mockUpdateBrand(id, input);
    return request<{id: number}>(`/brands/${id}`, {method: 'PUT', body: toBody(input)});
}

export function deleteBrand(id: number): Promise<void>{
    if (USE_MOCKS) return mockDeleteBrand(id);
    return request<void>(`/brands/${id}`, {method: 'DELETE'});
}