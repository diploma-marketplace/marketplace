import { Link, useParams } from 'react-router-dom';
import { ProductGallery, ProductNotFoundError, useProduct } from '@/entities/product';
import { ProductBuyBox } from '@/widgets/product-buy-box';
import { ProductTabs } from '@/widgets/product-tabs';
import { ApiError } from '@/shared/api';
import { Button, Skeleton } from '@/shared/ui';
import styles from './ProductPage.module.css';

function parseId(raw: string | undefined): number | undefined {
  if (!raw || !/^\d+$/.test(raw)) return undefined;
  return Number(raw);
}

function isNotFound(error: unknown): boolean {
  return (
    error instanceof ProductNotFoundError || (error instanceof ApiError && error.status === 404)
  );
}

export function ProductPage() {
  const { id: rawId } = useParams();
  const id = parseId(rawId);
  const { data: product, isPending, isError, error, refetch } = useProduct(id);

  if (id === undefined) return <NotFound />;

  if (isPending) {
    return (
      <div className={styles.page} aria-busy="true">
        <Skeleton height={20} width={240} />
        <div className={styles.top}>
          <Skeleton height={420} />
          <div className={styles.info}>
            <Skeleton height={36} />
            <Skeleton height={28} width={160} />
            <Skeleton height={120} />
          </div>
        </div>
        <Skeleton height={240} />
      </div>
    );
  }

  if (isError) {
    if (isNotFound(error)) return <NotFound />;
    return (
      <div className={styles.page}>
        <div role="alert" className={styles.state}>
          <p>Could not load the product.</p>
          <Button variant="primary" onClick={() => void refetch()}>
            Try again
          </Button>
        </div>
      </div>
    );
  }

  return (
    <div className={styles.page}>
      <nav aria-label="Breadcrumb" className={styles.breadcrumb}>
        <Link to="/catalog">Catalog</Link>
        <span aria-hidden="true"> / </span>
        <span>{product.categoryName}</span>
      </nav>

      <div className={styles.top}>
        <ProductGallery key={product.id} images={product.imageUrls} title={product.title} />

        <div className={styles.info}>
          <ProductBuyBox product={product} />
        </div>
      </div>

      <ProductTabs key={product.id} product={product} />
    </div>
  );
}

function NotFound() {
  return (
    <div className={styles.page}>
      <div className={styles.state}>
        <h1 className={styles.title}>Product not found</h1>
        <p>It may have been removed or the link is wrong.</p>
        <Link to="/catalog">
          <Button variant="primary">Back to catalog</Button>
        </Link>
      </div>
    </div>
  );
}