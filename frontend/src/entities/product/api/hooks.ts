import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { fetchFacets, fetchProducts, fetchQuickView } from './productApi';
import type { ProductQuery } from '../model/types';

export function useProducts(query: ProductQuery) {
  return useQuery({
    queryKey: ['products', query],
    queryFn: ({ signal }) => fetchProducts(query, signal),
    placeholderData: keepPreviousData,
  });
}

export function useFacets(category?: string) {
  return useQuery({
    queryKey: ['facets', category ?? 'all'],
    queryFn: () => fetchFacets(category),
    placeholderData: keepPreviousData,
  });
}

export function useQuickView(id: number, enabled: boolean) {
  return useQuery({
    queryKey: ['product', id, 'quick-view'],
    queryFn: ({ signal }) => fetchQuickView(id, signal),
    enabled: enabled,
    staleTime: 120000,
    placeholderData: keepPreviousData,
  });
}
