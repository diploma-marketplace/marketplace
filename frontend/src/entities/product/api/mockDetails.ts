import { mockProducts } from '../model/mocks';
import type { ProductPageDetails } from '../model/types';

function delay(ms: number, signal?: AbortSignal) {
    return new Promise<void>((resolve, reject) => {
        const id = window.setTimeout(resolve, ms);
        signal?.addEventListener('abort', () => {
            window.clearTimeout(id);
            reject(signal.reason);
        });
    });
}

function placeholder(label: string, color: string) {
    const svg = `<svg xmlns='http://www.w3.org/2000/svg' width='800' height='600'><rect width='100%' height='100%' fill='${color}'/><text x='50%' y='50%' font-size='48' text-anchor='middle' fill='white' font-family='sans-serif'>${label}</text></svg>`;
    return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

export class ProductNotFoundError extends Error {
    constructor() {
        super('Product not found');
        this.name = 'ProductNotFoundError';
    }
}

export async function mockFetchProductPage(
    id: number,
    signal?: AbortSignal,
): Promise<ProductPageDetails> {
    await delay(300, signal);
    const p = mockProducts.find((item) => item.id === id);
    if (!p) throw new ProductNotFoundError();

    return {
        id: p.id,
        title: p.title,
        description:
            'Detailed product description. Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore.',
        price: p.price,
        previousPrice: p.id % 3 === 0 ? Math.round(p.price * 1.15) : null,
        condition: p.condition,
        isMarketplace: p.sellerType === 'marketplace',
        stockQuantity: p.id % 5 === 0 ? 0 : p.stockQuantity,
        isInStock: p.id % 5 !== 0 && p.stockQuantity > 0,
        rating: p.rating ?? 0,
        reviewsCount: 12,
        categoryId: p.categoryId,
        categoryName: 'Category',
        brandName: p.brand ?? null,
        imageUrls:
            p.id % 4 === 0
                ? []
                : [
                    placeholder(`${p.title} · 1`, '#6b1d2f'),
                    placeholder(`${p.title} · 2`, '#884053'),
                    placeholder(`${p.title} · 3`, '#d4af37'),
                ],
        specifications: [
            { attributeId: 1, name: 'Brand', value: p.brand ?? '—' },
            { attributeId: 2, name: 'Weight', value: '1.4', unit: 'kg' },
            { attributeId: 3, name: 'Color', value: 'Black' },
            { attributeId: 4, name: 'Warranty', value: '12', unit: 'months' },
        ],
        seller: {
            id: p.sellerId,
            displayName: p.sellerType === 'marketplace' ? 'Future Market' : 'Seller ' + p.sellerId,
            sellerType: p.sellerType,
            isVerifiedSeller: p.sellerType !== 'fop',
            rating: 4.6,
            reviewsCount: 38,
        },
    };
}
