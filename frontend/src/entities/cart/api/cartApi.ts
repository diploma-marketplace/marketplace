import { USE_MOCKS } from '@/shared/config/env';
import { request } from '@/shared/api';
import {
  mockGetCart,
  mockAddCartItem,
  mockUpdateCartQuantity,
  mockRemoveCartItem,
  mockClearCart,
} from './mockApi';
import type {
  AddCartItemRequest,
  CartResponse,
  UpdateCartItemQuantityRequest,
} from '../model/types';

export const cartApi = {
  getCart: (signal?: AbortSignal): Promise<CartResponse> =>
    USE_MOCKS
      ? mockGetCart()
      : request<CartResponse>('/cart', { signal }),

  addItem: (body: AddCartItemRequest): Promise<CartResponse> =>
    USE_MOCKS
      ? mockAddCartItem(body)
      : request<CartResponse>('/cart/items', {
          method: 'POST',
          body,
        }),

  updateQuantity: (
    productId: number,
    body: UpdateCartItemQuantityRequest,
  ): Promise<CartResponse> =>
    USE_MOCKS
      ? mockUpdateCartQuantity(productId, body)
      : request<CartResponse>(`/cart/items/${productId}`, {
          method: 'PUT',
          body,
        }),

  removeItem: (productId: number): Promise<CartResponse> =>
    USE_MOCKS
      ? mockRemoveCartItem(productId)
      : request<CartResponse>(`/cart/items/${productId}`, {
          method: 'DELETE',
        }),

  clearCart: (): Promise<void> =>
    USE_MOCKS
      ? mockClearCart()
      : request<void>('/cart', {
          method: 'DELETE',
        }),
};
