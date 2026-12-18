import { mockCategories } from '@/entities/category';
import { mockProducts } from '../model/mocks';
import type {
  Product,
  ProductDetails,
  ProductFacets,
  ProductQuery,
  ProductsPage,
  ProductQuickView, ProductInput,
} from '../model/types';

function delay(ms: number, signal?: AbortSignal) {
  return new Promise<void>((resolve, reject) => {
    const id = window.setTimeout(resolve, ms);
    signal?.addEventListener('abort', () => {
      window.clearTimeout(id);
      reject(signal.reason);
    });
  });
}

const inCategory = (p: Product, slug?: string) => {
  if (!slug) return true;
  const cat = mockCategories.find((c) => c.slug === slug);
  return !cat || p.categoryId === cat.id;
};

export async function mockFetchProducts(
    q: ProductQuery,
    signal?: AbortSignal,
): Promise<ProductsPage> {
  await delay(300, signal);
  const text = q.q.toLowerCase();
  const items = mockProducts.filter(
      (p) =>
          inCategory(p, q.category) &&
          (!text || p.title.toLowerCase().includes(text)) &&
          (q.sellers.length === 0 || q.sellers.includes(p.sellerType)) &&
          (q.brands.length === 0 || (p.brand !== undefined && q.brands.includes(p.brand))) &&
          (q.conditions.length === 0 || q.conditions.includes(p.condition)) &&
          (q.min === undefined || p.price >= q.min) &&
          (q.max === undefined || p.price <= q.max),
  );
  items.sort((a, b) => {
    switch (q.sort) {
      case 'price_asc':
        return a.price - b.price;
      case 'price_desc':
        return b.price - a.price;
      case 'new':
        return b.id - a.id;
      default:
        return (b.rating ?? 0) - (a.rating ?? 0);
    }
  });
  const start = (q.page - 1) * q.pageSize;
  return {
    items: items.slice(start, start + q.pageSize),
    total: items.length,
    page: q.page,
    pageSize: q.pageSize,
  };
}

export async function mockFetchFacets(category?: string): Promise<ProductFacets> {
  await delay(150);
  const items = mockProducts.filter((p) => inCategory(p, category));
  const prices = items.map((p) => p.price);
  return {
    brands: [...new Set(items.map((p) => p.brand).filter((b): b is string => !!b))].sort(),
    conditions: [...new Set(items.map((p) => p.condition))],
    priceRange: { min: Math.min(...prices), max: Math.max(...prices) },
  };
}

export async function mockFetchQuickView(
    id: number,
    signal?: AbortSignal,
): Promise<ProductQuickView> {
  await delay(150, signal);
  const foundProduct = mockProducts.find((p) => p.id === id);
  const fullDescription = foundProduct?.description ?? 'Lorem ipsum dolor sit amet, ...';
  const shortDescription =
      fullDescription.length > 100 ? `${fullDescription.slice(0, 100)}...` : fullDescription;

  if (!foundProduct) {
    throw new Error('HTTP 404');
  }

  return {
    id: foundProduct.id,
    title: foundProduct.title,
    priceUah: foundProduct.price,
    previousPriceUah: foundProduct.id % 3 === 0 ? null : Math.round(foundProduct.price * 1.2),
    condition: foundProduct.condition === 'used' ? 'Used' : 'New',
    isMarketplace: foundProduct.sellerType === 'marketplace',
    isInStock: foundProduct.stockQuantity > 0,
    stockQuantity: foundProduct.stockQuantity,
    rating: foundProduct.rating ? foundProduct.rating : 0,
    reviewsCount: 10 + foundProduct.id * 3,
    imageUrls: [],
    shortDescription: shortDescription,
    keySpecifications: [
      { attributeId: 1, name: 'Brand', value: foundProduct.brand ?? 'Unknown', unit: null },
    ],
    seller: {
      id: foundProduct.sellerId,
      displayName: `Seller ${foundProduct.sellerId}`,
      sellerType: foundProduct.sellerType,
      isVerifiedSeller: foundProduct.sellerType !== 'fop',
      rating: 4,
      reviewsCount: 120,
    },
  };
}

export async function mockFetchProductDetails(id: number, signal?: AbortSignal): Promise<ProductDetails> {
  await delay(200, signal);
  const p = mockProducts.find((x) => x.id === id);
  if (!p) throw new Error('HTTP 404');
  return {
    id: p.id,
    title: p.title,
    description: p.description ?? '',
    categoryId: p.categoryId,
    price: p.price,
    condition: p.condition,
    stockQuantity: p.stockQuantity,
    imageUrls: p.imageUrl ? [p.imageUrl] : [],
    specifications: [],
    tags: [],
  };
}

let nextId = Math.max(...mockProducts.map((p) => p.id)) + 1;

export async function mockCreateProduct(input: ProductInput) {
  await delay(300);
  const product: Product = {
    id: nextId++, sellerId: 1, sellerType: 'marketplace', rating: 0,
    createdAt: new Date().toISOString(),
    title: input.title, description: input.description, categoryId: input.categoryId,
    price: input.price, condition: input.condition, stockQuantity: input.stockQuantity,
    imageUrl: input.imageUrls[0]
  };
  mockProducts.unshift(product);
  return { id: product.id };
}

export async function mockUpdateProduct(id: number, input: ProductInput) {
  await delay(300);
  const i = mockProducts.findIndex((p) => p.id === id);
  if (i === -1) throw new Error('HTTP 404');
  const { imageUrls, specifications: _specifications, brandId: _brandId, tags: _tags, ...fields } = input;
  mockProducts[i] = { ...mockProducts[i], ...fields, imageUrl: imageUrls[0] };
  return { id };
}

export async function mockDeleteProduct(id: number) {
  await delay(300);
  const i = mockProducts.findIndex((p) => p.id === id);
  if (i === -1) throw new Error('HTTP 404');
  mockProducts.splice(i, 1);
}