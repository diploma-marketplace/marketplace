import {ProductCard, useProducts, type ProductQuery} from '@/entities/product';
import styles from './sections.module.css';

const RECOMMENDED_QUERY: ProductQuery = {
    q: '',
    sellers: [],
    brands: [],
    conditions: [],
    sort: 'popular',
    page: 1,
    pageSize: 6,
};

export function RecommendedSection() {
    const { data, isError, isPending } = useProducts(RECOMMENDED_QUERY);

    return (
        <section className={styles.products} aria-labelledby="home-products-title">
            <h2 className="visually-hidden" id="home-products-title">
                Recommended products
            </h2>

            {isPending && <p role="status">Loading…</p>}

            {isError && <p role="alert">Couldn't load recommended products.</p>}

            {data && (
                <div className={styles.productGrid}>
                    {data.items.map((product) => (
                        <ProductCard product={product} key={product.id} />
                    ))}
                </div>
            )}
        </section>
    );
}
