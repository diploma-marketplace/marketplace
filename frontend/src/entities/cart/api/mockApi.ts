import { mockProducts } from '@/entities/product/model/mocks';
import type {
  AddCartItemRequest,
  CartItem,
  CartResponse,
  CartSellerGroup,
  CartSellerType,
  UpdateCartItemQuantityRequest,
} from '../model/types';

const STORAGE_KEY = 'future-market-cart';

let items: CartItem[] = loadCart();

function loadCart(): CartItem[] {
  try {
    const saved = localStorage.getItem(STORAGE_KEY);
    if (!saved) return [];

    const parsed: unknown = JSON.parse(saved);
    return Array.isArray(parsed) ? (parsed as CartItem[]) : [];
  } catch {
    return [];
  }
}

function saveCart(): void {
  localStorage.setItem(STORAGE_KEY, JSON.stringify(items));
}

function getSellerType(type: string): CartSellerType {
  switch (type) {
    case 'marketplace':
      return 'Marketplace';
    case 'company':
      return 'Company';
    case 'fop':
      return 'FOP';
    default:
      return 'Individual';
  }
}

function getSellerId(type: string, originalId: number): number {
  const ids: Record<string, number> = {
    marketplace: 1,
    company: 2,
    fop: 3,
  };

  return ids[type] ?? originalId;
}

function buildCart(): CartResponse {
  const groups = new Map<string, CartSellerGroup>();

  for (const item of items) {
    const product = mockProducts.find((p) => p.id === item.productId);
    if (!product) continue;

    const type = product.sellerType;
    const sellerId = getSellerId(type, product.sellerId);
    const groupKey = `${type}-${sellerId}`;

    if (!groups.has(groupKey)) {
      groups.set(groupKey, {
        sellerId,
        sellerDisplayName: `Test ${getSellerType(type)} seller`,
        sellerType: getSellerType(type),
        isVerifiedSeller: true,
        items: [],
        groupSubtotalUah: 0,
      });
    }

    const group = groups.get(groupKey)!;
    group.items.push(item);
    group.groupSubtotalUah += item.lineTotalUah;
  }

  return {
    sellerGroups: Array.from(groups.values()),
    totalItemsCount: items.reduce((sum, item) => sum + item.quantity, 0),
    totalAmountUah: items.reduce((sum, item) => sum + item.lineTotalUah, 0),
  };
}

export async function mockGetCart(): Promise<CartResponse> {
  return buildCart();
}

export async function mockAddCartItem(
  body: AddCartItemRequest,
): Promise<CartResponse> {
  const product = mockProducts.find((p) => p.id === body.productId);

  if (!product) {
    throw new Error('Product not found');
  }

  if (product.stockQuantity <= 0) {
    throw new Error('Product is out of stock');
  }

  const existing = items.find((item) => item.productId === body.productId);

  if (existing) {
    existing.quantity = Math.min(
      existing.quantity + body.quantity,
      existing.availableStock,
    );
    existing.lineTotalUah = existing.unitPriceUah * existing.quantity;
  } else {
    const quantity = Math.min(
      Math.max(1, body.quantity),
      product.stockQuantity,
    );

    items.push({
      productId: product.id,
      productTitle: product.title,
      productSlug: `product-${product.id}`,
      imageUrl: product.imageUrl ?? null,
      unitPriceUah: product.price,
      quantity,
      availableStock: product.stockQuantity,
      lineTotalUah: product.price * quantity,
    });
  }

  saveCart();
  return buildCart();
}

export async function mockUpdateCartQuantity(
  productId: number,
  body: UpdateCartItemQuantityRequest,
): Promise<CartResponse> {
  const item = items.find((entry) => entry.productId === productId);

  if (!item) {
    throw new Error('Cart item not found');
  }

  item.quantity = Math.max(
    1,
    Math.min(body.quantity, item.availableStock),
  );
  item.lineTotalUah = item.unitPriceUah * item.quantity;

  saveCart();
  return buildCart();
}

export async function mockRemoveCartItem(
  productId: number,
): Promise<CartResponse> {
  items = items.filter((item) => item.productId !== productId);

  saveCart();
  return buildCart();
}

export async function mockClearCart(): Promise<void> {
  items = [];
  saveCart();
}
