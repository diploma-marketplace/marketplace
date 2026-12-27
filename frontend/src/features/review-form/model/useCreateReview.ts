import { useMutation, useQueryClient } from '@tanstack/react-query';
import { createReview, reviewKeys } from '@/entities/review';

export function useCreateReview(productId: number) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: createReview,
    // the server recalculates product and seller ratings, so refetch everything that shows them
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: reviewKeys.product(productId) }),
        queryClient.invalidateQueries({ queryKey: ['product', productId] }),
        queryClient.invalidateQueries({ queryKey: ['products'] }),
      ]),
  });
}
