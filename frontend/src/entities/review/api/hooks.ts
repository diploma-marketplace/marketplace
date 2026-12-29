import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { fetchProductReviews } from './reviewApi';

export const reviewKeys = {
  product: (productId: number) => ['reviews', 'product', productId] as const,
};

export function useProductReviews(productId: number, page: number, pageSize: number) {
  return useQuery({
    queryKey: [...reviewKeys.product(productId), page, pageSize],
    queryFn: ({ signal }) => fetchProductReviews(productId, page, pageSize, signal),
    placeholderData: keepPreviousData,
  });
}
