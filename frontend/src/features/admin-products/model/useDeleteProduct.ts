import {useMutation} from "@tanstack/react-query";
import {useInvalidateProducts} from "@/features/admin-products/model/useInvalidateProducts.ts";
import {deleteProduct} from "@/entities/product/api/productApi.ts";

export function useDeleteProduct() {
    const invalidate = useInvalidateProducts();
    return useMutation({mutationFn: deleteProduct, onSuccess: (_, id) => invalidate(id)});
}