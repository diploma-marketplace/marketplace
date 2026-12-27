import {useMutation} from "@tanstack/react-query";
import {useInvalidateBrand} from "@/features/admin-brands/model/useInvalidateBrand.ts";
import {deleteBrand} from "@/entities/brand/api/brandApi.ts";

export function useDeleteBrand() {
    const invalidate = useInvalidateBrand()

    return useMutation({
        mutationFn: ({id}: {id: number}) =>
            deleteBrand(id),
        onSuccess: () => invalidate()
    })
}