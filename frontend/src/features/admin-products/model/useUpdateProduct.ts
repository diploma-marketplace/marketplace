import { useMutation } from '@tanstack/react-query';
import { updateProduct } from '@/entities/product/api/productApi.ts';
import type { Photo } from './formValues.ts';
import type { PublishInput } from './usePublishProducts.ts';
import { usePhotoUrls } from './usePhotoUrls.ts';
import { useInvalidateProducts } from './useInvalidateProducts.ts';

export function useUpdateProduct() {
    const invalidate = useInvalidateProducts();
    const resolvePhotos = usePhotoUrls();

    return useMutation({
        mutationFn: async ({ id, input, photos }: { id: number; input: PublishInput; photos: Photo[] }) => {
            const imageUrls = await resolvePhotos(photos);
            return updateProduct(id, { ...input, imageUrls });
        },
        onSuccess: (_, { id }) => invalidate(id),
    });
}
