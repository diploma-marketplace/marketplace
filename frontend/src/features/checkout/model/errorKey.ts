import { ApiError } from '@/shared/api';

const KNOWN = [
  'CART_EMPTY',
  'INSUFFICIENT_STOCK',
  'BUYER_ROLE_REQUIRED',
  'VALIDATION_ERROR',
  'NETWORK_ERROR',
  'ORDER_ALREADY_PAID',
  'ORDER_NOT_PAYABLE',
  'UNAUTHORIZED',
  'NOT_FOUND',
  'FORBIDDEN',
];

export const errorKey = (error: unknown) =>
  `checkout.errors.${error instanceof ApiError && KNOWN.includes(error.code) ? error.code : 'generic'}`;
