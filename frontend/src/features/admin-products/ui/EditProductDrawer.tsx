import { useMemo } from 'react';
import { useProductDetails } from '@/entities/product';
import { Button, Drawer } from '@/shared/ui';
import { toFormValues, type Photo } from '../model/formValues.ts';
import { mapProductError } from '../model/mapProductError.ts';
import { useUpdateProduct } from '../model/useUpdateProduct.ts';
import type { PublishInput } from '../model/usePublishProducts.ts';
import { ProductForm } from './ProductForm.tsx';
import styles from './ProductForm.module.css';

interface EditProductDrawerProps {
    productId: number | undefined;
    open: boolean;
    onClose: () => void;
    title?: string;
}

export function EditProductDrawer({ productId, open, onClose, title = 'Edit product' }: EditProductDrawerProps) {
    const details = useProductDetails(productId, open);
    const update = useUpdateProduct();

    const initialValues = useMemo(() => (details.data ? toFormValues(details.data) : undefined), [details.data]);

    const close = () => {
        if (update.isPending) return;
        update.reset();
        onClose();
    };

    const submit = async (input: PublishInput, photos: Photo[]) => {
        if (productId === undefined) return null;
        try {
            await update.mutateAsync({ id: productId, input, photos });
            update.reset();
            onClose();
            return null;
        } catch (error) {
            return mapProductError(error);
        }
    };

    return (
        <Drawer open={open} onClose={close} title={title}>
            {details.isFetching ? (
                <p className={styles.muted} role="status">Loading product…</p>
            ) : details.isError || !initialValues ? (
                <div className={styles.muted} role="alert">
                    Couldn't load this product.{' '}
                    <Button variant="ghost" onClick={() => details.refetch()}>Try again</Button>
                </div>
            ) : (
                <ProductForm
                    key={productId}
                    initialValues={initialValues}
                    submitLabel="Save changes"
                    pendingLabel="Saving…"
                    onSubmit={submit}
                    onCancel={close}
                />
            )}
        </Drawer>
    );
}
