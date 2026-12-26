import { useMutation } from '@tanstack/react-query';
import { createProduct } from '@/entities/product/api/productApi.ts';
import type { ProductInput } from '@/entities/product/model/types.ts';
import type { Photo } from './formValues.ts';
import { usePhotoUrls } from './usePhotoUrls.ts';
import { useInvalidateProducts } from './useInvalidateProducts.ts';

export type PublishInput = Omit<ProductInput, 'imageUrls'>;

export function usePublishProduct() {
    const invalidate = useInvalidateProducts();
    const resolvePhotos = usePhotoUrls();

    return useMutation({
        mutationFn: async ({ input, photos }: { input: PublishInput; photos: Photo[] }) => {
            const imageUrls = await resolvePhotos(photos);
            return createProduct({ ...input, imageUrls });
        },
        onSuccess: () => invalidate(),
    });
}
