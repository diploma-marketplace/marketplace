import { mockCategories } from '../model/mocks';
import type {Category, CategoryInput} from '../model/types';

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

export async function mockFetchCategories(signal?: AbortSignal): Promise<Category[]> {
    await delay(150, signal);
    return structuredClone(mockCategories);
}

let nextId = Math.max(...mockCategories.map((c) => c.id)) + 1;
export async function mockCreateCategory(input: CategoryInput) {
    await delay(300);
    const category: Category = {
        id: nextId++,
        name: input.name,
        slug: input.slug,
        parentId: input.parentId,
        children: [],
    };
    mockCategories.unshift(category);
    return { id: category.id };
}

export async function mockUpdateCategory(id: number, input: CategoryInput) {
    await delay(300);
    const i = mockCategories.findIndex((c) => c.id === id);
    if (i === -1) throw new Error('HTTP 404');
    const { ...fields } = input;
    mockCategories[i] = { ...mockCategories[i], ...fields};
    return { id };
}

export async function mockDeleteCategory(id: number) {
    await delay(300);
    const i = mockCategories.findIndex((c) => c.id === id);
    if (i === -1) throw new Error('HTTP 404');
    mockCategories.splice(i, 1);
}