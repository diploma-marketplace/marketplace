import { http } from '@/shared/api/http.ts';
import { request } from '@/shared/api';
import { USE_MOCKS } from '@/shared/config/env.ts';

export interface Brand {
    id: number;
    name: string;
}

export type AttributeDataType = 'Text' | 'Number' | 'Boolean' | 'Select';

export interface CategoryAttribute {
    id: number;
    name: string;
    unit: string | null;
    dataType: AttributeDataType;
    isRequired: boolean;
    allowedValues: string[];
    isFilterable: boolean;
    isComparable: boolean;
}

const delay = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

const MOCK_BRANDS: Brand[] = [
    { id: 1, name: 'Sony' },
    { id: 2, name: 'Keychron' },
    { id: 3, name: 'Logitech' },
];

const MOCK_ATTRIBUTES: CategoryAttribute[] = [
    { id: 1, name: 'Driver size', unit: 'mm', dataType: 'Number', isRequired: true, allowedValues: [], isFilterable: true, isComparable: true },
    { id: 2, name: 'Connection', unit: null, dataType: 'Select', isRequired: true, allowedValues: ['Wired', 'Wireless'], isFilterable: true, isComparable: true },
    { id: 3, name: 'Battery life', unit: 'hours', dataType: 'Number', isRequired: false, allowedValues: [], isFilterable: true, isComparable: true },
    { id: 4, name: 'Noise cancelling', unit: null, dataType: 'Boolean', isRequired: false, allowedValues: [], isFilterable: true, isComparable: true },
];

export async function fetchBrands(signal?: AbortSignal): Promise<Brand[]> {
    if (USE_MOCKS) {
        await delay(150);
        return MOCK_BRANDS;
    }
    return http<Brand[]>('/brands', { signal });
}

export async function fetchCategoryAttributes(categoryId: number, signal?: AbortSignal): Promise<CategoryAttribute[]> {
    if (USE_MOCKS) {
        await delay(150);
        return MOCK_ATTRIBUTES;
    }
    return http<CategoryAttribute[]>(`/categories/${categoryId}/attributes`, { signal });
}

export async function uploadProductImages(files: File[]): Promise<string[]> {
    if (USE_MOCKS) {
        await delay(300);
        return files.map((file) => URL.createObjectURL(file));
    }
    const body = new FormData();
    files.forEach((file) => body.append('files', file));
    return request<string[]>('/products/images', { method: 'POST', body });
}
