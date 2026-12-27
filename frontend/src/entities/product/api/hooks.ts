import { keepPreviousData, useQuery } from '@tanstack/react-query';
import {fetchFacets, fetchProductDetails, fetchProductPage, fetchProducts, fetchQuickView} from './productApi';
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

export function useProduct(id: number | undefined) {
  return useQuery({
    queryKey: ['product', id],
    queryFn: ({ signal }) => fetchProductPage(id as number, signal),
    enabled: id !== undefined && Number.isFinite(id),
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

export function useProductDetails(id: number | undefined, enabled = true) {
  return useQuery({
    queryKey: ['product', id, 'details'],
    queryFn: ({ signal }) => fetchProductDetails(id!, signal),
    enabled: enabled && id !== undefined,
    staleTime: 0,
    gcTime: 0,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  });
}
