export type SellerType = 'marketplace' | 'company' | 'fop';
export type Condition = 'new' | 'used';
export type SortKey = 'popular' | 'price_asc' | 'price_desc' | 'new';

export interface Product {
  id: number;
  sellerId: number;
  sellerType: SellerType;
  categoryId: number;
  title: string;
  description?: string;
  brand?: string;
  condition: Condition;
  price: number;
  stockQuantity: number;
  createdAt?: string;
  rating?: number;
  imageUrl?: string;
}

export interface ProductDetails {
  id: number;
  title: string;
  description: string;
  categoryId: number;
  brandId?: number;
  price: number;
  condition: Condition;
  stockQuantity: number;
  imageUrls: string[];
  specifications: { attributeId: number; value: string }[];
  tags: string[];
}

export interface ProductInput {
  title: string;
  description: string;
  categoryId: number;
  price: number;
  condition: Condition;
  stockQuantity: number;
  imageUrls: string[];
  brandId?: number;
  specifications: { attributeId: number; value: string }[];
  tags: string[];
}

export interface ProductQuery {
  q: string;
  category?: string;
  sellers: SellerType[];
  min?: number;
  max?: number;
  brands: string[];
  conditions: Condition[];
  sort: SortKey;
  page: number;
  pageSize: number;
}

export interface ProductsPage {
  items: Product[];
  total: number;
  page: number;
  pageSize: number;
}

export interface ProductFacets {
  brands: string[];
  conditions: Condition[];
  priceRange: { min: number; max: number };
}

export interface ProductSpec {
  attributeId: number;
  name: string;
  value: string;
  unit?: string | null;
}

export interface ProductSellerSummary {
  id: number;
  displayName: string;
  sellerType: SellerType;
  isVerifiedSeller: boolean;
  rating: number;
  reviewsCount: number;
}

export interface ProductAttributeValue {
  attributeId: number;
  name: string;
  value: string;
  unit: string | null;
}

export interface ProductQuickView {
  id: number;
  title: string;
  priceUah: number;
  previousPriceUah: number | null;
  condition: 'New' | 'Used';
  isMarketplace: boolean;
  isInStock: boolean;
  stockQuantity: number;
  rating: number;
  reviewsCount: number;
  imageUrls: string[];
  shortDescription: string;
  keySpecifications: ProductAttributeValue[];
  seller: ProductSellerSummary;
}

export interface ProductPageDetails {
  id: number;
  title: string;
  description: string;
  price: number;
  previousPrice?: number | null;
  condition: Condition;
  isMarketplace: boolean;
  stockQuantity: number;
  isInStock: boolean;
  rating: number;
  reviewsCount: number;
  categoryId: number;
  categoryName: string;
  brandName?: string | null;
  imageUrls: string[];
  specifications: ProductSpec[];
  seller: ProductSellerSummary;
}
