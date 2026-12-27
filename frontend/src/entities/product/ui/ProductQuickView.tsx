import type { ProductQuickView as ProductQuickViewData } from '../model/types';
import styles from './ProductQuickView.module.css';
import { Button, RatedName, Skeleton, StarRating } from '@/shared/ui';

interface ProductQuickViewProps {
  data: ProductQuickViewData | undefined;
  isLoading: boolean;
  isError: boolean;
  refetch: () => void;
}

export function ProductQuickView({ data, isLoading, isError, refetch }: ProductQuickViewProps) {
  if (isError) {
    return (
      <>
        <p>Failed to load.</p>
        <Button variant="primary" onClick={() => refetch()}>
          Retry
        </Button>
      </>
    );
  }
  if (!data) return isLoading ? <Skeleton height={60} /> : null;

  return (
    <div className={styles.quickViewedCard}>
      <p className={styles.shortDescription}>{data.shortDescription}</p>
      <ul className={styles.specifications}>
        {data.keySpecifications.map((attribute) => (
          <li key={attribute.attributeId}>
            <strong>{attribute.name}</strong>
            <p>
              {attribute.value}
              {attribute.unit ? ` ${attribute.unit}` : ''}
            </p>
          </li>
        ))}
      </ul>
      <p className={styles.rating_and_count}>
        <StarRating value={data.rating} size="sm" />
        <span>
          {data.rating.toFixed(1)} ({data.reviewsCount})
        </span>
      </p>
      <p className={styles.stock}>{data.isInStock ? 'In stock' : 'Out of stock'}</p>
      <p className={styles.sellerName}>
        <RatedName
          name={data.seller.displayName}
          rating={data.seller.rating}
          reviewsCount={data.seller.reviewsCount}
        />
      </p>
    </div>
  );
}
