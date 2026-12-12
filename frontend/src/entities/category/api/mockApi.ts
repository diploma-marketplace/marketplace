import { mockCategories } from '../model/mocks';
import type { Category } from '../model/types';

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