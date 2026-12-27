import { request } from '@/shared/api';
import type { Order, OrderStatus, PaymentStatus, ShippingDetails } from '@/features/checkout';

// Mirrors OrderSummaryDto. deliveryMethod is omitted: the backend always returns "Courier".
export interface OrderSummary {
  id: number;
  orderNumber: string;
  sellerName: string;
  status: OrderStatus;
  paymentStatus: PaymentStatus;
  totalItemsCount: number;
  totalAmountUah: number;
  createdAt: string;
}

export interface OrderDetails extends Order {
  buyerId: number;
  // only addressOrBranch is real here: it holds the whole "city, address (name, phone)" line
  shipping: Pick<ShippingDetails, 'addressOrBranch'>;
  trackingNumber?: string | null;
  items: {
    productId: number;
    productTitle: string;
    productImageUrl?: string | null;
    quantity: number;
    unitPriceUah: number;
    lineTotalUah: number;
  }[];
  createdAt: string;
}

export interface OrdersPage {
  items: OrderSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export const PAGE_SIZE = 10;

export const ordersApi = {
  getMy: (page: number, status: OrderStatus | '', signal?: AbortSignal) => {
    const query = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
    if (status) query.set('status', status);
    return request<OrdersPage>(`/orders/my?${query}`, { signal });
  },
  getById: (orderId: number, signal?: AbortSignal) =>
    request<OrderDetails>(`/orders/${orderId}`, { signal }),
};
