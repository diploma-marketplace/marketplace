import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ReviewCard, useProductReviews } from '@/entities/review';
import { ReviewForm } from '@/features/review-form';
import { EmptyState, ErrorState, Pagination, Skeleton, StarRating } from '@/shared/ui';
import styles from './ProductReviews.module.css';

const PAGE_SIZE = 5;

interface ProductReviewsProps {
  productId: number;
  sellerId: number;
  rating: number;
  reviewsCount: number;
}

export function ProductReviews({ productId, sellerId, rating, reviewsCount }: ProductReviewsProps) {
  const { t } = useTranslation();
  const [page, setPage] = useState(1);
  const { data, isPending, isError, isFetching, refetch } = useProductReviews(
    productId,
    page,
    PAGE_SIZE,
  );

  return (
    <div className={styles.root}>
      <div className={styles.side}>
        <div className={styles.summary}>
          {reviewsCount > 0 ? (
            <>
              <p className={styles.average}>{rating.toFixed(1)}</p>
              <div>
                <StarRating value={rating} size="lg" />
                <p className={styles.count}>{t('reviews.count', { count: reviewsCount })}</p>
              </div>
            </>
          ) : (
            <p className={styles.count}>{t('reviews.noRating')}</p>
          )}
        </div>
        <ReviewForm productId={productId} sellerId={sellerId} onCreated={() => setPage(1)} />
      </div>

      <div className={styles.list} aria-busy={isFetching}>
        {isPending && Array.from({ length: 3 }, (_, i) => <Skeleton key={i} height={120} />)}

        {isError && (
          <ErrorState
            message={t('reviews.loadError')}
            onRetry={() => void refetch()}
            isRetrying={isFetching}
          />
        )}

        {data && data.totalCount === 0 && (
          <EmptyState title={t('reviews.emptyTitle')} description={t('reviews.emptyText')} />
        )}

        {data?.items.map((review) => (
          <ReviewCard key={review.id} review={review} />
        ))}

        {data && <Pagination page={page} pageCount={data.totalPages} onChange={setPage} />}
      </div>
    </div>
  );
}
