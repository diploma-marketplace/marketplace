import { Drawer } from '@/shared/ui';
import { mapProductError } from '../model/mapProductError.ts';
import { usePublishProduct, type PublishInput } from '../model/usePublishProducts.ts';
import type { Photo } from '../model/formValues.ts';
import { ProductForm } from './ProductForm.tsx';

interface ProductDrawerProps {
    open: boolean;
    onClose: () => void;
    publisherName?: string;
    title?: string;
}

export function ProductDrawer({
                                  open,
                                  onClose,
                                  publisherName = 'Future Market',
                                  title = 'Add marketplace product',
                              }: ProductDrawerProps) {
    const publish = usePublishProduct();

    const close = () => {
        if (publish.isPending) return;
        publish.reset();
        onClose();
    };

    const submit = async (input: PublishInput, photos: Photo[]) => {
        try {
            await publish.mutateAsync({ input, photos });
            publish.reset();
            onClose();
            return null;
        } catch (error) {
            return mapProductError(error);
        }
    };

    return (
        <Drawer open={open} onClose={close} title={title}>
            <ProductForm publisherName={publisherName} onSubmit={submit} onCancel={close} />
        </Drawer>
    );
}
