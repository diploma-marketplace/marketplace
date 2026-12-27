import type { Condition, ProductPageDetails, SellerType } from '../model/types';

type ApiSellerType = 'FOP' | 'Company' | 'Marketplace' | 'ThirdParty' | 'Individual';

export interface ApiProductDetails {
  id: number;
  title: string;
  description: string;
  priceUah: number;
  previousPriceUah?: number | null;
  condition: 'New' | 'Used';
  isMarketplace: boolean;
  stockQuantity: number;
  isInStock: boolean;
  rating: number;
  reviewsCount: number;
  categoryId: number;
  categoryName: string;
  brandName?: string | null;
  imageUrls: string[];
  specifications: {
    attributeId: number;
    name: string;
    value: string;
    unit?: string | null;
  }[];
  seller: {
    id: number;
    displayName: string;
    sellerType: ApiSellerType;
    isVerifiedSeller: boolean;
    rating: number;
    reviewsCount: number;
  };
}

const SELLER_TYPES: Record<ApiSellerType, SellerType> = {
  Marketplace: 'marketplace',
  Company: 'company',
  FOP: 'fop',
  ThirdParty: 'fop',
  Individual: 'fop',
};

export function mapProductDetails(dto: ApiProductDetails): ProductPageDetails {
  const condition: Condition = dto.condition === 'Used' ? 'used' : 'new';

  return {
    id: dto.id,
    title: dto.title,
    description: dto.description,
    price: dto.priceUah,
    previousPrice: dto.previousPriceUah ?? null,
    condition,
    isMarketplace: dto.isMarketplace,
    stockQuantity: dto.stockQuantity,
    isInStock: dto.isInStock,
    rating: dto.rating,
    reviewsCount: dto.reviewsCount,
    categoryId: dto.categoryId,
    categoryName: dto.categoryName,
    brandName: dto.brandName ?? null,
    imageUrls: dto.imageUrls,
    specifications: dto.specifications,
    seller: {
      id: dto.seller.id,
      displayName: dto.seller.displayName,
      sellerType: SELLER_TYPES[dto.seller.sellerType] ?? 'fop',
      isVerifiedSeller: dto.seller.isVerifiedSeller,
      rating: dto.seller.rating,
      reviewsCount: dto.seller.reviewsCount,
    },
  };
}
