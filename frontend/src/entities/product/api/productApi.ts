import { USE_MOCKS } from '@/shared/config/env';
import { http } from '@/shared/api/http';
import {
  mockCreateProduct,
  mockDeleteProduct,
  mockFetchFacets, mockFetchProductDetails,
  mockFetchProducts,
  mockFetchQuickView,
  mockUpdateProduct
} from './mockApi';
import type {
  Product,
  ProductDetails,
  ProductFacets,
  ProductQuery,
  ProductQuickView,
  ProductsPage, SellerType,
  SortKey
} from '../model/types';
import {type ApiProductDetails, mapProductDetails} from "@/entities/product/api/mapProductDetails.ts";
import {request} from "@/shared/api";
import {mockFetchProductDetails} from "@/entities/product/api/mockDetails.ts";
  SellerType,
  SortKey, ProductInput, ProductDetails,
} from '../model/types';
import {request} from "@/shared/api";

interface ProductCardDto {
  id: number;
  title: string;
  primaryImageUrl: string | null;
  priceUah: number;
  condition: 'New' | 'Used';
  stockQuantity: number;
  rating: number;
  categoryId: number;
  seller: { id: number; sellerType: string };
}

interface PagedDto<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

interface CategoryNode {
  id: number;
  slug: string;
  children: CategoryNode[];
}

const SORT_TO_API: Record<SortKey, string> = {
  popular: 'Popular',
  price_asc: 'PriceAsc',
  price_desc: 'PriceDesc',
  new: 'Newest',
};

const SELLER_TO_API: Record<SellerType, string> = {
  marketplace: 'Marketplace',
  company: 'Company',
  fop: 'FOP',
};

const SELLER_FROM_API: Record<string, SellerType> = {
  Marketplace: 'marketplace',
  Company: 'company',
  FOP: 'fop',
  Individual: 'fop',
  ThirdParty: 'fop',
};

async function resolveCategoryId(slug?: string): Promise<number | undefined> {
  if (!slug) return undefined;
  const find = (nodes: CategoryNode[]): number | undefined => {
    for (const node of nodes) {
      const id = node.slug === slug ? node.id : find(node.children);
      if (id !== undefined) return id;
    }
  };
  return find(await http<CategoryNode[]>('/categories'));
}

function toApiParams(q: ProductQuery, categoryId?: number): URLSearchParams {
  const p = new URLSearchParams();
  if (q.q) p.set('q', q.q);
  if (categoryId) p.set('categoryId', String(categoryId));
  if (q.sellers.length === 1) p.set('sellerType', SELLER_TO_API[q.sellers[0]]);
  if (q.conditions.length === 1) p.set('condition', q.conditions[0] === 'new' ? 'New' : 'Used');
  if (q.min !== undefined) p.set('minPrice', String(q.min));
  if (q.max !== undefined) p.set('maxPrice', String(q.max));
  p.set('sortBy', SORT_TO_API[q.sort]);
  p.set('page', String(q.page));
  p.set('pageSize', String(q.pageSize));
  return p;
}

const toProduct = (d: ProductCardDto): Product => ({
  id: d.id,
  title: d.title,
  price: d.priceUah,
  imageUrl: d.primaryImageUrl ?? undefined,
  condition: d.condition === 'Used' ? 'used' : 'new',
  stockQuantity: d.stockQuantity,
  rating: d.rating,
  categoryId: d.categoryId,
  sellerId: d.seller.id,
  sellerType: SELLER_FROM_API[d.seller.sellerType] ?? 'fop',
});

const toBody = (i: ProductInput) => ({
  title: i.title,
  description: i.description,
  categoryId: i.categoryId,
  priceUah: i.price,
  condition: i.condition === 'used' ? 'Used' : 'New',
  stockQuantity: i.stockQuantity,
  imageUrls: i.imageUrls,
  brandId: i.brandId,
  specifications: i.specifications,
  tags: i.tags,
});

export async function fetchProducts(q: ProductQuery, signal?: AbortSignal): Promise<ProductsPage> {
  if (USE_MOCKS) return mockFetchProducts(q, signal);
  const categoryId = await resolveCategoryId(q.category);
  const r = await http<PagedDto<ProductCardDto>>(`/products?${toApiParams(q, categoryId)}`, {
    signal,
  });
  return { items: r.items.map(toProduct), total: r.totalCount, page: r.page, pageSize: r.pageSize };
}

export async function fetchFacets(category?: string): Promise<ProductFacets> {
  if (USE_MOCKS) return mockFetchFacets(category);
  const categoryId = await resolveCategoryId(category);
  const base = new URLSearchParams({ page: '1', pageSize: '1' });
  if (categoryId) base.set('categoryId', String(categoryId));

  const asc = new URLSearchParams(base);
  asc.set('sortBy', 'PriceAsc');
  const desc = new URLSearchParams(base);
  desc.set('sortBy', 'PriceDesc');

  const [lo, hi] = await Promise.all([
    http<PagedDto<ProductCardDto>>(`/products?${asc}`),
    http<PagedDto<ProductCardDto>>(`/products?${desc}`),
  ]);
  return {
    brands: [],
    conditions: ['new', 'used'],
    priceRange: {
      min: Math.floor(lo.items[0]?.priceUah ?? 0),
      max: Math.ceil(hi.items[0]?.priceUah ?? 0),
    },
  };
}
export async function fetchProductDetails(
    id: number,
    signal?: AbortSignal,
): Promise<ProductDetails> {
  if (USE_MOCKS) return mockFetchProductDetails(id, signal);
  const dto = await request<ApiProductDetails>(`/products/${id}`, { signal });
  return mapProductDetails(dto);
}

export function fetchQuickView(id: number, signal?: AbortSignal): Promise<ProductQuickView> {
  if (USE_MOCKS) return mockFetchQuickView(id, signal);
  return http<ProductQuickView>(`/products/${id}/quick-view`, { signal });
}

interface ProductDetailsDto {
  id: number;
  title: string;
  description: string;
  categoryId: number;
  brandId: number | null;
  priceUah: number;
  condition: 'New' | 'Used';
  stockQuantity: number;
  imageUrls: string[];
  specifications: { attributeId: number; value: string }[];
  tags: string[];
}

export async function fetchProductDetails(id: number, signal?: AbortSignal): Promise<ProductDetails> {
  if (USE_MOCKS) return mockFetchProductDetails(id, signal);
  const d = await http<ProductDetailsDto>(`/products/${id}`, { signal });
  return {
    id: d.id,
    title: d.title,
    description: d.description,
    categoryId: d.categoryId,
    brandId: d.brandId ?? undefined,
    price: d.priceUah,
    condition: d.condition === 'Used' ? 'used' : 'new',
    stockQuantity: d.stockQuantity,
    imageUrls: d.imageUrls,
    specifications: d.specifications.map(({ attributeId, value }) => ({ attributeId, value })),
    tags: d.tags
  };
}

export function createProduct(input: ProductInput): Promise<{id: number}> {
  if (USE_MOCKS) return mockCreateProduct(input);
  return request<{id: number}>('/products', {method: "POST", body: toBody(input)});
}

export function updateProduct(id: number, input: ProductInput): Promise<{id: number}> {
  if (USE_MOCKS) return mockUpdateProduct(id, input);
  return request<{id: number}>(`/products/${id}`, {method: "PUT", body: toBody(input)});
}

export function deleteProduct(id: number): Promise<void> {
  if (USE_MOCKS) return mockDeleteProduct(id);
  return request<void>(`/products/${id}`, {method: "DELETE"});
}