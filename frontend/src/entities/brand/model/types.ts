export type BrandStatus = 'active' | 'inactive';

export interface Brand {
    id: number;
    name: string;
    slug: string;
    logoUrl?: string | null;
    productsCount?: number;
    status?: BrandStatus;
}

export interface BrandInput {
    name: string;
    slug: string;
    logoUrl?: string | null;
    status?: BrandStatus;
}

export interface BrandsQuery {
    q: string;
    page: number;
    pageSize: number;
}

export interface BrandsPage {
    items: Brand[];
    total: number;
    page: number;
    pageSize: number;
}
