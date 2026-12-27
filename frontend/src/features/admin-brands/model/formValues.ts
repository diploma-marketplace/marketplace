import type {Brand, BrandInput, BrandStatus} from "@/entities/brand";

export const LIMITS = {
    nameMin: 2,
    nameMax: 120,
    slugMin: 2,
    slugMax: 120,
    logoUrlMax: 500,
} as const;

export interface BrandFormValues {
    name: string;
    slug: string;
    slugEdited: boolean;
    logoUrl: string;
    status: BrandStatus;
}

export function createEmptyValues(): BrandFormValues {
    return {
        name: '',
        slug: '',
        slugEdited: false,
        logoUrl: '',
        status: 'inactive'
    };
}

export function toFormValues(brand: Brand): BrandFormValues {
    return {
        name: brand.name,
        slug: brand.slug,
        slugEdited: true,
        logoUrl: brand.logoUrl ?? '',
        status: brand.status ?? 'inactive',
    };
}

export function slugify(name: string): string {
    return name
        .normalize('NFKD')
        .replace(/[\u0300-\u036f]/g, '')
        .toLowerCase()
        .replace(/[^a-z0-9]+/g, '-')
        .replace(/^-+|-+$/g, '')
        .slice(0, LIMITS.slugMax);
}

export interface FormErrors {
    name?: string;
    slug?: string;
    logoUrl?: string;
}

const SLUG_RE = /^[a-z0-9]+(?:[-_][a-z0-9]+)*$/;

export function validate(values: BrandFormValues): FormErrors {
    const errors: FormErrors = {};
    const name = values.name.trim();
    const slug = values.slug.trim();

    if (name.length < LIMITS.nameMin || name.length > LIMITS.nameMax) {
        errors.name = `Enter a name of ${LIMITS.nameMin}–${LIMITS.nameMax} characters.`;
    }

    if (slug === '') {
        errors.slug = 'Enter a slug.';
    } else if (slug.length < LIMITS.slugMin || slug.length > LIMITS.slugMax || !SLUG_RE.test(slug)) {
        errors.slug = 'Use lowercase letters, digits, hyphens and underscores only (e.g. wireless-headphones).';
    }

    const logoUrl = values.logoUrl.trim();
    if (logoUrl !== '') {
        if (logoUrl.length > LIMITS.logoUrlMax) {
            errors.logoUrl = `Logo URL is too long (max ${LIMITS.logoUrlMax} characters).`;
        } else if (!isHttpUrl(logoUrl)) {
            errors.logoUrl = 'Enter a valid http(s) URL.';
        }
    }

    return errors;
}

function isHttpUrl(value: string): boolean {
    try {
        const { protocol } = new URL(value);
        return protocol === 'http:' || protocol === 'https:';
    } catch {
        return false;
    }
}

export const hasErrors = (errors: FormErrors) => Object.values(errors).some((v) => v !== undefined);

export function toBrandInput(values: BrandFormValues): BrandInput {
    return {
        name: values.name.trim(),
        slug: values.slug.trim(),
        logoUrl: values.logoUrl.trim() || null,
    };
}