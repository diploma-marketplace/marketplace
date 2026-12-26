import {useInvalidateCategories} from "@/features/admin-categories/model/useInvalidateCategories.ts";
import {useMutation} from "@tanstack/react-query";
import {updateCategory} from "@/entities/category/api/categoryApi.ts";
import type {CategoryInput} from "@/entities/category/model/types.ts";

export function useUpdateCategory() {
    const invalidate = useInvalidateCategories();
    return useMutation({
        mutationFn: async ({id, input}: { id: number, input: CategoryInput }) => {
            return updateCategory(id, input);
        },
        onSuccess: () => invalidate(),
    });
}