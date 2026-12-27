import { useSyncExternalStore } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth, useAuthModal } from '@/features/auth';
import { ApiError } from '@/shared/api';
import { commerceApi } from '../api/commerceApi';
import { COMPARE_LIMIT, localStore } from './localStore';

interface ProductInfo {
  id: number;
  sellerId: number;
  isInStock: boolean;
}

function toMessage(error: unknown): string | null {
  if (!error) return null;
  return error instanceof ApiError ? error.message : 'Something went wrong. Try again.';
}

export function useProductActions(product: ProductInfo) {
  const { status, session } = useAuth();
  const { openLogin } = useAuthModal();
  const queryClient = useQueryClient();
  const compare = useSyncExternalStore(localStore.subscribe, localStore.getSnapshot);

  const userId = session?.userId;
  const isGuest = status === 'anonymous';
  const isBuyer = status === 'authenticated' && session?.role === 'User';
  const isOwn = userId === product.sellerId;

  let blockedReason: string | null = null;
  if (status === 'authenticated' && session?.role !== 'User') {
    blockedReason = 'Only buyer accounts can buy products or use the wishlist.';
  } else if (isOwn) {
    blockedReason = 'This is your own listing.';
  }

  const cartKey = ['cart', userId] as const;
  const wishlistKey = ['wishlist', userId] as const;
  const queriesEnabled = isBuyer && !isOwn;

  const cartQuery = useQuery({
    queryKey: cartKey,
    queryFn: ({ signal }) => commerceApi.getCart(signal),
    enabled: queriesEnabled,
  });
  const wishlistQuery = useQuery({
    queryKey: wishlistKey,
    queryFn: ({ signal }) => commerceApi.getWishlist(signal),
    enabled: queriesEnabled,
  });

  const cartMutation = useMutation({
    mutationFn: (add: boolean) =>
      add ? commerceApi.addToCart(product.id) : commerceApi.removeFromCart(product.id),
    // add/remove both return the fresh cart
    onSuccess: (cart) => queryClient.setQueryData(cartKey, cart),
  });
  const wishlistMutation = useMutation({
    mutationFn: (add: boolean) =>
      add ? commerceApi.addToWishlist(product.id) : commerceApi.removeFromWishlist(product.id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: wishlistKey }),
  });

  const inCart =
    cartQuery.data?.sellerGroups.some((g) => g.items.some((i) => i.productId === product.id)) ??
    false;
  const inWishlist = wishlistQuery.data?.items.some((i) => i.productId === product.id) ?? false;
  const inCompare = compare.includes(product.id);
  const compareFull = !inCompare && compare.length >= COMPARE_LIMIT;

  const cartBusy = cartMutation.isPending || (queriesEnabled && cartQuery.isPending);
  const wishlistBusy = wishlistMutation.isPending || (queriesEnabled && wishlistQuery.isPending);

  const guarded = (action: () => void) => () => {
    if (isGuest) openLogin();
    else if (isBuyer && !blockedReason) action();
  };

  return {
    inCart,
    inWishlist,
    inCompare,
    compareFull,
    blockedReason,
    cartBusy,
    wishlistBusy,
    error: toMessage(cartMutation.error ?? wishlistMutation.error),
    canBuy: product.isInStock || inCart,
    toggleCart: guarded(() => {
      wishlistMutation.reset();
      cartMutation.mutate(!inCart);
    }),
    toggleWishlist: guarded(() => {
      cartMutation.reset();
      wishlistMutation.mutate(!inWishlist);
    }),
    toggleCompare: () => localStore.toggle(product.id),
  };
}