import type { Condition, ProductDetails } from '@/entities/product/model/types.ts';
import type { PublishInput } from './usePublishProducts.ts';
import type { CategoryAttribute } from '../api/catalogRefsApi.ts';

export const LIMITS = {
    titleMin: 3,
    titleMax: 200,
    descriptionMin: 10,
    descriptionMax: 10_000,
    priceMin: 0.01,
    priceMax: 100_000_000,
    stockMax: 1_000_000,
    specMax: 500,
    photosMax: 10,
    photoBytes: 5 * 1024 * 1024,
} as const;

export const PHOTO_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

export type Photo = File | string;

export interface ProductFormValues {
    title: string;
    description: string;
    categoryId: string;
    brandId: string;
    price: string;
    condition: Condition;
    stock: string;
    specs: Record<number, string>;
    photos: Photo[];
    tags: string[];
}

export const emptyValues: ProductFormValues = {
    title: '',
    description: '',
    categoryId: '',
    brandId: '',
    price: '',
    condition: 'new',
    stock: '0',
    specs: {},
    photos: [],
    tags: [],
};

export function toFormValues(product: ProductDetails): ProductFormValues {
    return {
        title: product.title,
        description: product.description,
        categoryId: String(product.categoryId),
        brandId: product.brandId !== undefined ? String(product.brandId) : '',
        price: String(product.price),
        condition: product.condition,
        stock: String(product.stockQuantity),
        specs: Object.fromEntries(product.specifications.map((s) => [s.attributeId, s.value])),
        photos: [...product.imageUrls],
        tags: [...product.tags],
    };
}

export interface FormErrors {
    title?: string;
    description?: string;
    categoryId?: string;
    price?: string;
    stock?: string;
    photos?: string;
    specs?: Record<number, string>;
    tags?: string[];
}

const parsePrice = (raw: string) => Number(raw.trim().replace(',', '.'));

export function validate(values: ProductFormValues, attributes: CategoryAttribute[]): FormErrors {
    const errors: FormErrors = {};
    const title = values.title.trim();
    const description = values.description.trim();

    if (title.length < LIMITS.titleMin || title.length > LIMITS.titleMax) {
        errors.title = `Enter a title of ${LIMITS.titleMin}–${LIMITS.titleMax} characters.`;
    }
    if (description.length < LIMITS.descriptionMin || description.length > LIMITS.descriptionMax) {
        errors.description = `Enter a description of at least ${LIMITS.descriptionMin} characters.`;
    }
    if (!values.categoryId) errors.categoryId = 'Select a category.';

    const price = parsePrice(values.price);
    if (!/^\d+([.,]\d{1,2})?$/.test(values.price.trim()) || price < LIMITS.priceMin || price > LIMITS.priceMax) {
        errors.price = 'Enter a price of 0.01 or more, with up to 2 decimals.';
    }

    const stock = Number(values.stock);
    if (!/^\d+$/.test(values.stock.trim()) || stock > LIMITS.stockMax) {
        errors.stock = `Enter a whole number from 0 to ${LIMITS.stockMax.toLocaleString('en-US')}.`;
    }

    if (values.photos.length === 0) errors.photos = 'Add at least one photo.';

    const specErrors: Record<number, string> = {};
    for (const attr of attributes) {
        const value = (values.specs[attr.id] ?? '').trim();
        if (value === '') {
            if (attr.isRequired) specErrors[attr.id] = 'This field is required.';
        } else if (value.length > LIMITS.specMax) {
            specErrors[attr.id] = `Use at most ${LIMITS.specMax} characters.`;
        } else if (attr.dataType === 'Number' && !Number.isFinite(Number(value.replace(',', '.')))) {
            specErrors[attr.id] = 'Enter a number.';
        }
    }
    if (Object.keys(specErrors).length > 0) errors.specs = specErrors;

    return errors;
}

export const hasErrors = (errors: FormErrors) => Object.keys(errors).length > 0;

export function toPublishInput(values: ProductFormValues, attributes: CategoryAttribute[]): PublishInput {
    const specifications = attributes
        .map((attr) => ({ attributeId: attr.id, value: (values.specs[attr.id] ?? '').trim() }))
        .filter((spec) => spec.value !== '')
        .map((spec) => {
            const attr = attributes.find((a) => a.id === spec.attributeId);
            return attr?.dataType === 'Number' ? { ...spec, value: spec.value.replace(',', '.') } : spec;
        });

    return {
        title: values.title.trim(),
        description: values.description.trim(),
        categoryId: Number(values.categoryId),
        brandId: values.brandId ? Number(values.brandId) : undefined,
        price: parsePrice(values.price),
        condition: values.condition,
        stockQuantity: Number(values.stock),
        specifications,
        tags: values.tags,
    };
}
