import {useInvalidateProducts} from "@/features/admin-products/model/useInvalidateProducts.ts";
import {useMutation} from "@tanstack/react-query";
import {createProduct} from "@/entities/product/api/productApi.ts";

export function useCreateProduct() {
    const invalidate = useInvalidateProducts();
    return useMutation({ mutationFn: createProduct, onSuccess: () => invalidate() });
}