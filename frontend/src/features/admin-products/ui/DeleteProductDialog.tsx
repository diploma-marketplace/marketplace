import {ConfirmDialog} from "@/shared/ui";
import {useDeleteProduct} from "@/features/admin-products/model/useDeleteProduct.ts";
import type {Product} from "@/entities/product";

export function DeleteProductDialog({ product, onClose, onDeleted }: { product: Product | null; onClose: () => void, onDeleted?: () => void }) {
    const del = useDeleteProduct();
    return (
        <ConfirmDialog
            open={product !== null}
            title="Delete product"
            description={`Delete "${product?.title ?? ''}"? This can't be undone.`}
            confirmLabel="Delete" cancelLabel="Cancel" tone="danger"
            isPending={del.isPending} error={del.error?.message}
            onClose={onClose}
            onConfirm={() => product && del.mutate(product.id, { onSuccess: () => {onDeleted?.(); onClose()} })}
        />
    );
}