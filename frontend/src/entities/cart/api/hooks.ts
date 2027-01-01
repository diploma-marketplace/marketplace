
import {
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query';
import { cartApi } from './cartApi';
import type {
  AddCartItemRequest,
  CartResponse,
} from '../model/types';

export const cartQueryKey = ['cart'] as const;

export function useCart(enabled = true) {
  return useQuery({
    queryKey: cartQueryKey,
    queryFn: ({ signal }) => cartApi.getCart(signal),
    enabled,
  });
}

export function useAddCartItem() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (body: AddCartItemRequest) => cartApi.addItem(body),
    onSuccess: (data) => {
      queryClient.setQueryData<CartResponse>(cartQueryKey, data);
    },
  });
}

export function useUpdateCartQuantity() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({
      productId,
      quantity,
    }: {
      productId: number;
      quantity: number;
    }) =>
      cartApi.updateQuantity(productId, { quantity }),
    onSuccess: (data) => {
      queryClient.setQueryData<CartResponse>(cartQueryKey, data);
    },
  });
}

export function useRemoveCartItem() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (productId: number) =>
      cartApi.removeItem(productId),
    onSuccess: (data) => {
      queryClient.setQueryData<CartResponse>(cartQueryKey, data);
    },
  });
}

export function useClearCart() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: () => cartApi.clearCart(),
    onSuccess: () => {
      queryClient.setQueryData<CartResponse>(cartQueryKey, {
        sellerGroups: [],
        totalItemsCount: 0,
        totalAmountUah: 0,
      });
    },
  });
}
