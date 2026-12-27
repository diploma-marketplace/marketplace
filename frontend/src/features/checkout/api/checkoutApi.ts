import { request } from '@/shared/api';

// Types mirror the backend DTOs (CartWishlistDtos.cs, OrderPaymentDtos.cs, OrderEnums.cs).

export type DeliveryMethod = 'Courier' | 'PostOffice' | 'Pickup';
export type PaymentMethod = 'TestCard' | 'CashOnDelivery';
export type PaymentStatus = 'Pending' | 'Succeeded' | 'Failed' | 'Refunded';
export type OrderStatus =
  | 'Created'
  | 'Paid'
  | 'ConfirmedBySeller'
  | 'Shipped'
  | 'Delivered'
  | 'Completed'
  | 'Cancelled'
  | 'Returned';

export interface CheckoutCartItem {
  productId: number;
  productTitle: string;
  imageUrl?: string | null;
  quantity: number;
  availableStock: number;
  lineTotalUah: number;
}

export interface CheckoutCart {
  sellerGroups: { sellerId: number; sellerDisplayName: string; items: CheckoutCartItem[] }[];
  totalItemsCount: number;
  totalAmountUah: number;
}

export interface ShippingDetails {
  recipientFullName: string;
  recipientPhone: string;
  deliveryMethod: DeliveryMethod;
  city: string;
  addressOrBranch: string;
  notes?: string | null;
}

export interface Order {
  id: number;
  orderNumber: string;
  sellerName: string;
  status: OrderStatus;
  paymentMethod: PaymentMethod;
  paymentStatus: PaymentStatus;
  totalAmountUah: number;
}

export interface CheckoutOrders {
  orders: Order[];
  grandTotalUah: number;
}

export interface Payment {
  paymentId: number;
  orderId: number;
  status: PaymentStatus;
  failureReason?: string | null;
}

export const checkoutApi = {
  getCart: (signal?: AbortSignal) => request<CheckoutCart>('/cart', { signal }),
  // one order per seller; the backend empties the cart and reserves stock
  createOrders: (shipping: ShippingDetails, paymentMethod: PaymentMethod) =>
    request<CheckoutOrders>('/orders', { method: 'POST', body: { shipping, paymentMethod } }),
  getOrder: (orderId: number, signal?: AbortSignal) =>
    request<Order>(`/orders/${orderId}`, { signal }),
  initiatePayment: (orderId: number) =>
    request<Payment>('/payments/checkout', { method: 'POST', body: { orderId } }),
  // the backend rejects any card data, so only the simulated outcome is sent
  confirmPayment: (paymentId: number, simulateSuccess: boolean) =>
    request<Payment>(`/payments/${paymentId}/confirm`, {
      method: 'POST',
      body: { simulateSuccess },
    }),
};
