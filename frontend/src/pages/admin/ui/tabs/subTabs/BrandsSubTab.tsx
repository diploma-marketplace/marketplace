import styles from "@/pages/admin/ui/tabs/Tabs.module.css";
import {Badge, Button, ErrorState, Table, type TableColumn, TableFooter, TextField} from "@/shared/ui";
import {type Brand, useBrands} from "@/entities/brand";
import {useMemo, useState} from "react";
import {useDebouncedValue} from "@/shared/lib";
import {BrandModal, EditBrandModal, DeleteBrandDialog} from "@/features/admin-brands";

const EMPTY_BRANDS: Brand[] = [];
const PAGE_SIZE = 6

export function BrandsSubTab() {
    const brands = useBrands();

    const [page, setPage] = useState(1);
    const [search, setSearch] = useState("");
    const debouncedSearch = useDebouncedValue(search)
    const [isModalOpen, setIsModalOpen] = useState(false);
    const [editingId, setEditingId] = useState<number | null>(null);
    const [deletingBrand, setDeletingBrand] = useState<Brand | null>(null);

    const allBrands = brands.data ?? EMPTY_BRANDS;

    const filteredBrands = useMemo(() => {
        const query = debouncedSearch.trim().toLowerCase();
        if (!query) return allBrands;
        return allBrands.filter(
            (brand) =>
                brand.name.toLowerCase().includes(query) ||
                brand.slug.toLowerCase().includes(query),
        );
    }, [allBrands, debouncedSearch]);

    const pageCount = Math.max(1, Math.ceil(filteredBrands.length / PAGE_SIZE));
    const currentPage = Math.min(page, pageCount);

    const pageRows = useMemo(
        () => filteredBrands.slice((currentPage - 1) * PAGE_SIZE, currentPage * PAGE_SIZE),
        [filteredBrands, currentPage],
    );

    const columns: TableColumn<Brand>[] = [
        {
            key: "brand",
            header: "Brand",
            cell: (row) => row.name
        },
        {
            key: "slug",
            header: "Slug",
            cell: (row) => row.slug
        },
        {
            key: "products",
            header: "Products",
            cell: (row) => row.productsCount
        },
        {
            key: "status",
            header: "Status",
            cell: (row) => (<Badge>{row.status}</Badge>)
        },
        {
            key: "actions",
            header: "Actions",
            cell: (row) => (
                <div>
                    <Button variant="ghost" onClick={() => setEditingId(row.id)}>Edit</Button>
                    <Button variant="ghost" onClick={() => setDeletingBrand(row)}>Delete</Button>
                </div>
            )
        }
    ]

    const handleSearch = (value: string) => {
        setSearch(value)
        setPage(1)
    }

    const handleDeleted = () => {
        if ((brands.data?.length ?? 0) === 1 && page > 1) {
            setPage((p) => p - 1);
        }
    };

    return (
        <div className={styles.page}>
            <div className={styles.glance}>
                <div>
                    <h2 className={styles.title}>Brands</h2>
                    <p className={styles.subtitle}>Maintain brands used across marketplace products.</p>
                </div>
                <div>
                    <Button variant="primary" className={styles.glanceBtn} onClick={() => setIsModalOpen(true)}>+ Add brand</Button>
                </div>
            </div>

            <div className={styles.sorting}>
                <div className={styles.search}>
                    <TextField
                        label="Search brands"
                        id="search"
                        value={search}
                        onChange={(e) => handleSearch(e.target.value)}
                    />
                </div>
            </div>
            <div className={styles.table}>
                {brands.isError && <ErrorState message="Failed to load products." onRetry={() => brands.refetch()} />}
                <Table
                    caption="Brands"
                    columns={columns}
                    rows={pageRows}
                    getRowKey={(row) => row.id ?? null}
                    isLoading={brands.isLoading}
                    footer={
                        <TableFooter
                            page={currentPage}
                            pageSize={PAGE_SIZE}
                            totalCount={allBrands.length}
                            onPageChange={setPage}
                        />
                    }
                />
            </div>
            <BrandModal open={isModalOpen} onClose={() => setIsModalOpen(false)} />
            <EditBrandModal brandId={editingId} onClose={() => setEditingId(null)} />
            <DeleteBrandDialog brand={deletingBrand} onClose={() => setDeletingBrand(null)} onDeleted={handleDeleted} />
        </div>
    )
}