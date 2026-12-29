import { request } from '@/shared/api';

export interface CartResponse {
  sellerGroups: { items: { productId: number }[] }[];
}

export interface WishlistPage {
  items: { productId: number }[];
}

export const commerceApi = {
  getCart: (signal?: AbortSignal) => request<CartResponse>('/cart', { signal }),
  addToCart: (productId: number) =>
    request<CartResponse>('/cart/items', { method: 'POST', body: { productId, quantity: 1 } }),
  removeFromCart: (productId: number) =>
    request<CartResponse>(`/cart/items/${productId}`, { method: 'DELETE' }),


  getWishlist: (signal?: AbortSignal) =>
    request<WishlistPage>('/wishlist?page=1&pageSize=100', { signal }),
  addToWishlist: (productId: number) =>
    request<unknown>(`/wishlist/${productId}`, { method: 'POST' }),
  removeFromWishlist: (productId: number) =>
    request<void>(`/wishlist/${productId}`, { method: 'DELETE' }),
};