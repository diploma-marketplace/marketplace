import {useQuery} from "@tanstack/react-query";
import {fetchCategories} from "./categoryApi.ts";
import {fetchCategoryAttributes} from "@/entities/category/api/categoryAttributesApi.ts";

export function useCategories() {
    return useQuery({
        queryKey: ['categories'],
        queryFn: ({ signal }) => fetchCategories(signal)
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