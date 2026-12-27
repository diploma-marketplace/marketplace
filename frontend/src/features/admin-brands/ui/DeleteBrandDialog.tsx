import {ConfirmDialog} from "@/shared/ui";
import {useDeleteBrand} from "@/features/admin-brands";
import type {Brand} from "@/entities/brand";

export function DeleteBrandDialog({ brand, onClose, onDeleted }: { brand: Brand | null; onClose: () => void, onDeleted?: () => void }) {
    const del = useDeleteBrand();
    return (
        <ConfirmDialog
            open={brand !== null}
            title="Delete brand"
            description={`Delete "${brand?.name ?? ''}"? This can't be undone.`}
            confirmLabel="Delete" cancelLabel="Cancel" tone="danger"
            isPending={del.isPending} error={del.error?.message}
            onClose={onClose}
            onConfirm={() => brand && del.mutate(brand, { onSuccess: () => {onDeleted?.(); onClose()} })}
        />
    );
}