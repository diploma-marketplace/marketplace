import { keepPreviousData, useQuery } from '@tanstack/react-query';
import type { OrderStatus } from '@/features/checkout';
import { ordersApi } from '../api/ordersApi';

export function useMyOrders(userId: number | undefined, page: number, status: OrderStatus | '') {
  return useQuery({
    queryKey: ['orders', userId, status, page],
    queryFn: ({ signal }) => ordersApi.getMy(page, status, signal),
    enabled: userId !== undefined,
    placeholderData: keepPreviousData,
  });
}

export function useOrderDetails(userId: number | undefined, orderId: number) {
  return useQuery({
    // under ['order', userId, orderId], so a payment refreshes it; separate from the
    // checkout entry, which holds the POST response with a differently shaped address
    queryKey: ['order', userId, orderId, 'details'],
    queryFn: ({ signal }) => ordersApi.getById(orderId, signal),
    enabled: userId !== undefined,
  });
}
