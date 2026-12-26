import styles from "./Tabs.module.css";
import {
    Badge,
    Button,
    ErrorState,
    Select,
    Skeleton,
    Table,
    type TableColumn,
    TableFooter,
    TextField
} from "@/shared/ui";
import {useAdminAnalytics} from "@/features/admin-overview";
import {type Product, type ProductQuery, type SellerType, useProducts} from "@/entities/product";
import {useState} from "react";
import {useDebouncedValue} from "@/shared/lib";
import {type Category, useCategories} from "@/entities/category";
import {EditProductDrawer, ProductDrawer, DeleteProductDialog} from "@/features/admin-products";
import {flattenCategories} from "@/features/admin-categories/model/formValues.ts";

export function ProductsTab() {
    const [search, setSearch] = useState("");
    const debouncedSearch = useDebouncedValue(search)
    const [sellerType, setSellerType] = useState<SellerType | undefined>(undefined);
    const [category, setCategory] = useState<string | undefined>(undefined);
    const [page, setPage] = useState(1);
    const [isDrawerOpen, setIsDrawerOpen] = useState(false);
    const [editingId, setEditingId] = useState<number | undefined>(undefined);
    const [deletingProduct, setDeletingProduct] = useState<Product | null>(null);


    const query: ProductQuery = {
        q: debouncedSearch,
        category: category,
        sellers: sellerType ? [sellerType] : [],
        brands: [],
        conditions: [],
        sort: "new",
        page: page,
        pageSize: 6
    }

    const analytics = useAdminAnalytics()
    const products = useProducts(query)
    const categories = useCategories()

    const flattened = categories.data ? flattenCategories(categories.data) : []

    const isAnalyticsLoading = analytics.isPending || (analytics.isError && analytics.isFetching);
    const showAnalyticsError = analytics.isError && !analytics.isFetching;

    const handleSearch = (value: string) => {
        setSearch(value);
        setPage(1);
    };

    const handleSellerType = (value: string) => {
        setSellerType(value === "" ? undefined : (value as SellerType));
        setPage(1);
    }

    const handleCategory = (value: string) => {
        setCategory(value === "" ? undefined : value);
        setPage(1);
    }

    const handleReset = () => {
        setSearch("");
        setSellerType(undefined);
        setCategory(undefined);
        setPage(1);
    };

    const handleDeleted = () => {
        if ((products.data?.items.length ?? 0) === 1 && page > 1) {
            setPage((p) => p - 1);
        }
    };

    const categoryNames = new Map<number, string>();

    const collect = (nodes: Category[]) => {
        nodes.forEach((node) => {
            categoryNames.set(node.id, node.name);
            collect(node.children);
        });
    };

    collect(categories.data ?? []);

    const columns: TableColumn<Product>[] = [
        {
            key: "product",
            header: "Product",
            cell: (row) => (
                <div className={styles.flexCell}>
                    {row.imageUrl && (
                        <img src={row.imageUrl} className={styles.fixedImage} alt={row.title}/>
                    )}
                    <strong>{row.title}</strong>
                </div>
            ),
        },
        {
            key: "category",
            header: "Category",
            cell: (row) => categoryNames.get(row.categoryId) ?? "-",
        },
        {
            key: "seller",
            header: "Seller",
            cell: (row) => (
                <Badge>{row.sellerType}</Badge>
            )
        },
        {
            key: "price",
            header: "Price",
            align: "start",
            cell: (row) => (<span>₴{row.price}</span>),
        },
        {
            key: "stock",
            header: "Stock",
            cell:(row) => row.stockQuantity
        },
        {
            key: "rating",
            header: "Rating",
            cell: (row) => row.rating
        },
        {
            key: "actions",
            header: "Actions",
            cell: (row) => (
                <div>
                    <Button variant="ghost" onClick={() => setEditingId(row.id)}>Edit</Button>
                    <Button variant="ghost" onClick={() => setDeletingProduct(row)}>Delete</Button>
                </div>
            )
        }
    ];

    return (
        <div className={styles.page}>
            {isAnalyticsLoading && (
                <div className={styles.grid} aria-busy="true">
                    {Array.from({ length: 6 }, (_, index) => (
                        <Skeleton key={index} height={120} />
                    ))}
                </div>
            )}
            {showAnalyticsError && <ErrorState message="Failed to load data." onRetry={() => analytics.refetch()} />}

            <div className={styles.glance}>
                <div>
                    <h2 className={styles.title}>Products</h2>
                    {analytics.data && <p className={styles.subtitle}>Manage {analytics.data.totalActiveProductsCount} marketplace and seller listings.</p>}
                </div>
                <div>
                    <Button variant="primary" className={styles.glanceBtn} onClick={() => setIsDrawerOpen(true)}>+ Add marketplace product</Button>
                </div>
            </div>

            <div className={styles.sorting}>
                <div className={styles.search}>
                    <TextField
                        label="Search title"
                        id="search"
                        value={search}
                        onChange={(e) => handleSearch(e.target.value)}
                    />
                </div>
                <div className={styles.sortOption}>
                    <Select
                        label="Seller type"
                        id="sellers"
                        placeholder="Seller type: All"
                        value={sellerType ?? ""}
                        onChange={(e) => handleSellerType(e.target.value)}
                        options={[
                            { value: "marketplace", label: "Marketplace" },
                            { value: "company", label: "Company" },
                            { value: "fop", label: "FOP" },
                        ]}
                    />
                </div>
                <div className={styles.sortOption}>
                    <Select
                        label="Category"
                        id="categories"
                        placeholder="Category: All"
                        value={category ?? ""}
                        onChange={(e) => handleCategory(e.target.value)}
                        options={flattened.map((c) =>
                            ({label: c.name, value: c.slug})
                        ) ?? []}
                    />
                </div>
                <div className={styles.resetBtn}>
                    <Button variant="ghost" onClick={handleReset} className={styles.sortingBtn}>Reset</Button>
                </div>
            </div>
            <div className={styles.table}>
                {products.isError && <ErrorState message="Failed to load products." onRetry={() => products.refetch()} />}
                <Table
                    caption="Products"
                    columns={columns}
                    rows={products.data?.items ?? []}
                    getRowKey={(row) => row.id}
                    isLoading={products.isPending}
                    footer={
                        <TableFooter
                            page={page}
                            pageSize={6}
                            totalCount={products.data?.total ?? 0}
                            onPageChange={setPage}
                        />
                    }
                />
            </div>
            <ProductDrawer open={isDrawerOpen} onClose={() => setIsDrawerOpen(false)} />
            <EditProductDrawer
                productId={editingId}
                open={editingId !== undefined}
                onClose={() => setEditingId(undefined)}
            />
            <DeleteProductDialog product={deletingProduct} onClose={() => setDeletingProduct(null)} onDeleted={handleDeleted} />
        </div>
    )
}