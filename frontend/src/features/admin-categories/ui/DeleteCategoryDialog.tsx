import {ConfirmDialog} from "@/shared/ui";
import type {Category} from "@/entities/category";
import {useDeleteCategory} from "@/features/admin-categories";

interface Props {
    category: Category | null;
    onClose: () => void,
    onDeleted?: (id: number) => void;
}

export function DeleteCategoryDialog({ category, onClose, onDeleted }: Props) {
    const del = useDeleteCategory();
    const close = () => {
        del.reset();
        onClose();
    }

    return (
        <ConfirmDialog
            open={category !== null}
            title="Delete category"
            description={`Delete "${category?.name ?? ''}"? This can't be undone.`}
            confirmLabel="Delete" cancelLabel="Cancel" tone="danger"
            isPending={del.isPending} error={del.error?.message}
            onClose={close}
            onConfirm={() => category && del.mutate(category.id, { onSuccess: () => {onDeleted?.(category.id); close()} })}
        />
    );
}