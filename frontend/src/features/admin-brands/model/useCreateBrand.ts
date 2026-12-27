import {useMutation} from "@tanstack/react-query";
import type {BrandInput} from "@/entities/brand";
import {useInvalidateBrand} from "@/features/admin-brands/model/useInvalidateBrand.ts";
import {createBrand} from '@/entities/brand/api/brandApi';


export function useCreateBrand() {
    const invalidate = useInvalidateBrand()
    return useMutation({
        mutationFn: ({input}: {input: BrandInput}) =>
            createBrand(input),
        onSuccess: () => invalidate()
    })
}