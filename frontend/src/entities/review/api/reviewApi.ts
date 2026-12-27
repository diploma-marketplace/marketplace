import { request } from '@/shared/api';
import { USE_MOCKS } from '@/shared/config/env';
import type { NewReview, Review, ReviewsPage } from '../model/types';
import { mockCreateReview, mockFetchProductReviews } from './mockApi';

export function fetchProductReviews(
  productId: number,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<ReviewsPage> {
  if (USE_MOCKS) return mockFetchProductReviews(productId, page, pageSize);
  const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
  return request<ReviewsPage>(`/reviews/product/${productId}?${params}`, { signal });
}

export function createReview(input: NewReview): Promise<Review> {
  if (USE_MOCKS) return mockCreateReview(input);
  return request<Review>('/reviews', { method: 'POST', body: input });
}
