import { useQuery } from '@tanstack/react-query';
import { fetchBrands, fetchCategoryAttributes } from '../api/catalogRefsApi.ts';

export function useBrands() {
    return useQuery({
        queryKey: ['brands'],
        queryFn: ({ signal }) => fetchBrands(signal),
        staleTime: 5 * 60_000,
    });
}

export function useCategoryAttributes(categoryId: number | undefined) {
    return useQuery({
        queryKey: ['categories', categoryId, 'attributes'],
        queryFn: ({ signal }) => fetchCategoryAttributes(categoryId!, signal),
        enabled: categoryId !== undefined,
        staleTime: 5 * 60_000,
    });
}
