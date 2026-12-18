import type { Product } from '@/entities/product';

const STORAGE_KEY = 'future-market-wishlist';

export function getWishlist(): Product[] {
  try {
    const saved = localStorage.getItem(STORAGE_KEY);

    if (!saved) return [];

    const products: unknown = JSON.parse(saved);

    return Array.isArray(products) ? (products as Product[]) : [];
  } catch {
    return [];
  }
}

export function saveWishlist(products: Product[]): void {
  localStorage.setItem(STORAGE_KEY, JSON.stringify(products));
}

export function addWishlistProduct(product: Product): Product[] {
  const products = getWishlist();

  if (products.some((item) => item.id === product.id)) {
    return products;
  }

  const updated = [...products, product];
  saveWishlist(updated);

  return updated;
}

export function removeWishlistProduct(productId: number): Product[] {
  const updated = getWishlist().filter(
    (product) => product.id !== productId,
  );

  saveWishlist(updated);

  return updated;
}