import { mockBrands } from '../model/mocks';
import type { Brand, BrandInput } from '../model/types';
import { ApiError } from '@/shared/api';

function delay(ms: number, signal?: AbortSignal) {
    return new Promise<void>((resolve, reject) => {
        if (signal?.aborted) {
            reject(signal.reason);
            return;
        }
        const id = window.setTimeout(resolve, ms);
        signal?.addEventListener(
            'abort',
            () => {
                window.clearTimeout(id);
                reject(signal.reason);
            },
            { once: true },
        );
    });
}

/* ───────────── helpers ───────────── */

const notFound = (what: string) => new ApiError(404, 'NOT_FOUND', `${what} was not found.`);

function assertSlugFree(slug: string, exceptId?: number) {
    if (mockBrands.some((b) => b.slug === slug && b.id !== exceptId)) {
        throw new ApiError(409, 'BRAND_SLUG_TAKEN', `Brand with slug '${slug}' already exists.`);
    }
}

export async function mockFetchBrands(signal?: AbortSignal): Promise<Brand[]> {
    await delay(150, signal);
    return structuredClone(mockBrands);
}

let nextId = Math.max(0, ...mockBrands.map((b) => b.id)) + 1;

export async function mockCreateBrand(input: BrandInput) {
    await delay(300);
    assertSlugFree(input.slug);

    const brand: Brand = {
        id: nextId++,
        name: input.name,
        slug: input.slug,
        logoUrl: input.logoUrl ?? null,
        productsCount: 0,
        status: input.status ?? 'active',
    };
    mockBrands.unshift(brand);
    return { id: brand.id };
}

export async function mockUpdateBrand(id: number, input: BrandInput) {
    await delay(300);
    const brand = mockBrands.find((b) => b.id === id);
    if (!brand) throw notFound('Brand');
    assertSlugFree(input.slug, id);

    brand.name = input.name;
    brand.slug = input.slug;
    brand.logoUrl = input.logoUrl ?? null;
    if (input.status) brand.status = input.status;
    return { id };
}

export async function mockDeleteBrand(id: number) {
    await delay(300);
    const i = mockBrands.findIndex((b) => b.id === id);
    if (i === -1) throw notFound('Brand');
    if (mockBrands[i].productsCount > 0) {
        throw new ApiError(400, 'BRAND_NOT_EMPTY', 'Cannot delete a brand that has linked products.');
    }
    mockBrands.splice(i, 1);
}