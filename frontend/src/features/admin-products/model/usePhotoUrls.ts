import { useRef } from 'react';
import { uploadProductImages } from '../api/catalogRefsApi.ts';
import type { Photo } from './formValues.ts';

export function usePhotoUrls() {
    const uploaded = useRef(new WeakMap<File, string>());

    return async (photos: Photo[]): Promise<string[]> => {
        const pending = photos.filter((p): p is File => typeof p !== 'string' && !uploaded.current.has(p));
        if (pending.length > 0) {
            const urls = await uploadProductImages(pending);
            pending.forEach((file, i) => uploaded.current.set(file, urls[i]));
        }
        return photos.map((p) => (typeof p === 'string' ? p : uploaded.current.get(p)!));
    };
}
