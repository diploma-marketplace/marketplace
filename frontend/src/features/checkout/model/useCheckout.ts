import { useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  checkoutApi,
  type Order,
  type PaymentMethod,
  type ShippingDetails,
} from '../api/checkoutApi';

const orderKey = (userId: number | undefined, orderId: number) =>
  ['order', userId, orderId] as const;

export function useCheckoutCart(userId: number | undefined, enabled: boolean) {
  return useQuery({
    // under the shared ['cart'] prefix, so cart changes elsewhere invalidate it too
    queryKey: ['cart', userId, 'checkout'],
    queryFn: ({ signal }) => checkoutApi.getCart(signal),
    enabled,
    staleTime: 0,
  });
}

export function useOrders(userId: number | undefined, orderIds: number[]) {
  return useQueries({
    queries: orderIds.map((id) => ({
      queryKey: orderKey(userId, id),
      queryFn: ({ signal }: { signal: AbortSignal }) => checkoutApi.getOrder(id, signal),
      enabled: userId !== undefined,
    })),
  });
}

export function useCreateOrders(userId: number | undefined) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (input: { shipping: ShippingDetails; paymentMethod: PaymentMethod }) =>
      checkoutApi.createOrders(input.shipping, input.paymentMethod),
    onSuccess: ({ orders }) => {
      orders.forEach((order) => queryClient.setQueryData(orderKey(userId, order.id), order));
    },
    // also on failure: the cart or the stock may have changed
    onSettled: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: ['cart'] }),
        queryClient.invalidateQueries({ queryKey: ['orders'] }),
      ]),
  });
}

/** Pays the orders one by one: the backend takes one payment per order. */
export function usePayOrders(userId: number | undefined) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({ orders, success }: { orders: Order[]; success: boolean }) => {
      let paid = true;
      for (const order of orders) {
        const session = await checkoutApi.initiatePayment(order.id);
        const result = await checkoutApi.confirmPayment(session.paymentId, success);
        if (result.status !== 'Succeeded') paid = false;
      }
      return paid;
    },
    // the server is the source of truth, also when a request failed halfway
    onSettled: (_paid, _error, { orders }) =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: ['orders'] }),
        ...orders.map((order) =>
          queryClient.invalidateQueries({ queryKey: orderKey(userId, order.id) }),
        ),
      ]),
  });
}

export const isPaid = (order: Order) => order.paymentStatus === 'Succeeded';

export const isPayable = (order: Order) =>
  order.paymentMethod === 'TestCard' && order.status === 'Created' && !isPaid(order);
