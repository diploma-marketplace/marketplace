import {useInvalidateBrand} from "@/features/admin-brands/model/useInvalidateBrand.ts";
import {useMutation} from "@tanstack/react-query";
import type {BrandInput} from "@/entities/brand";
import {updateBrand} from "@/entities/brand/api/brandApi.ts";

export function useUpdateBrand() {
    const invalidate = useInvalidateBrand()
    return useMutation({
        mutationFn: async ({id, input}: {id: number, input: BrandInput}) => {
            return updateBrand(id, input)
        },
        onSuccess: () => invalidate()
    })
}