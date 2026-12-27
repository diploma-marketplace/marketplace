import { useTranslation } from 'react-i18next';
import type { ProductPageDetails } from '@/entities/product';
import { useProductActions } from '@/features/product-actions';
import { formatPrice } from '@/shared/lib';
import { Button, RatedName, StarRating } from '@/shared/ui';
import styles from './ProductBuyBox.module.css';

export function ProductBuyBox({ product }: { product: ProductPageDetails }) {
  const { t } = useTranslation();
  const actions = useProductActions({
    id: product.id,
    sellerId: product.seller.id,
    isInStock: product.isInStock,
  });

  const hasOldPrice = product.previousPrice != null && product.previousPrice > product.price;
  const discount = hasOldPrice
    ? Math.round((1 - product.price / (product.previousPrice as number)) * 100)
    : 0;

  return (
    <section className={styles.box} aria-label="Purchase">
      <h1 className={styles.title}>{product.title}</h1>

      <a className={styles.rating} href="#reviews">
        {product.reviewsCount > 0 ? (
          <>
            <StarRating value={product.rating} />
            <span>{product.rating.toFixed(1)}</span>
            <span className={styles.muted}>
              {t('reviews.count', { count: product.reviewsCount })}
            </span>
          </>
        ) : (
          <span className={styles.muted}>{t('reviews.noRating')}</span>
        )}
      </a>

      <p className={styles.seller}>
        <span className={styles.muted}>{t('reviews.seller')}: </span>
        <RatedName
          name={product.seller.displayName}
          rating={product.seller.rating}
          reviewsCount={product.seller.reviewsCount}
        />
      </p>

      <div className={styles.badges}>
        <span className={styles.badge}>{product.condition === 'used' ? 'Used' : 'New'}</span>
        {product.isMarketplace && <span className={styles.badge}>From Future Market</span>}
      </div>

      <div className={styles.priceRow}>
        <p className={styles.price}>{formatPrice(product.price)}</p>
        {hasOldPrice && (
          <>
            <p className={styles.oldPrice}>
              <span className="visually-hidden">Previous price </span>
              {formatPrice(product.previousPrice as number)}
            </p>
            <span className={styles.discount}>−{discount}%</span>
          </>
        )}
      </div>

      <p className={product.isInStock ? styles.inStock : styles.outOfStock} role="status">
        {product.isInStock
          ? product.stockQuantity <= 5
            ? `In stock, only ${product.stockQuantity} left`
            : 'In stock'
          : 'Out of stock'}
      </p>

      <div className={styles.actions}>
        <Button
          variant="primary"
          className={styles.buy}
          aria-pressed={actions.inCart}
          disabled={!actions.canBuy || actions.blockedReason !== null || actions.cartBusy}
          onClick={actions.toggleCart}
        >
          {actions.inCart ? '✓ In cart' : 'Buy'}
        </Button>

        <Button
          variant={actions.inWishlist ? 'primary' : 'secondary'}
          aria-pressed={actions.inWishlist}
          disabled={actions.blockedReason !== null || actions.wishlistBusy}
          onClick={actions.toggleWishlist}
        >
          {actions.inWishlist ? '♥ In wishlist' : '♡ Wishlist'}
        </Button>

        <Button
          variant={actions.inCompare ? 'primary' : 'secondary'}
          aria-pressed={actions.inCompare}
          disabled={actions.compareFull}
          title={actions.compareFull ? 'You can compare up to 4 products' : undefined}
          onClick={() => actions.toggleCompare()}
        >
          {actions.inCompare ? '✓ Comparing' : 'Compare'}
        </Button>
      </div>

      {actions.blockedReason && <p className={styles.notice}>{actions.blockedReason}</p>}
      {actions.error && (
        <p className={styles.error} role="alert">
          {actions.error}
        </p>
      )}
    </section>
  );
}
