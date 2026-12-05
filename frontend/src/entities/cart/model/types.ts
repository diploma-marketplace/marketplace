export type CartSellerType =
  | 'Marketplace'
  | 'Company'
  | 'FOP'
  | 'ThirdParty'
  | 'Individual';

export interface CartItem {
  productId: number;
  productTitle: string;
  productSlug: string;
  imageUrl: string | null;
  unitPriceUah: number;
  quantity: number;
  availableStock: number;
  lineTotalUah: number;
}

export interface CartSellerGroup {
  sellerId: number;
  sellerDisplayName: string;
  sellerType: CartSellerType;
  isVerifiedSeller: boolean;
  items: CartItem[];
  groupSubtotalUah: number;
}

export interface CartResponse {
  sellerGroups: CartSellerGroup[];
  totalItemsCount: number;
  totalAmountUah: number;
}

export interface AddCartItemRequest {
  productId: number;
  quantity: number;
}

export interface UpdateCartItemQuantityRequest {
  quantity: number;
}
