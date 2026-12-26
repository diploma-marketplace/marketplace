import {useInvalidateCategories} from "@/features/admin-categories/model/useInvalidateCategories.ts";
import {useMutation} from "@tanstack/react-query";
import {deleteCategory} from "@/entities/category/api/categoryApi.ts";

export function useDeleteCategory() {
    const invalidate = useInvalidateCategories()
    return useMutation({
        mutationFn: (id: number) => deleteCategory(id),
        onSuccess: () => invalidate()})
}