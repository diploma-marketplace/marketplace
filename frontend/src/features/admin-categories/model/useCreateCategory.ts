import {useInvalidateCategories} from "@/features/admin-categories/model/useInvalidateCategories.ts";
import {useMutation} from "@tanstack/react-query";
import {createCategory} from "@/entities/category/api/categoryApi";
import type {AttributeInput, CategoryInput} from "@/entities/category";

export function useCreateCategory() {
    const invalidate = useInvalidateCategories();
    return useMutation({
        mutationFn: ({input, attributes}: { input: CategoryInput, attributes?: AttributeInput[] }) =>
            createCategory(input, attributes),
        onSuccess: () => invalidate(),
    });
}