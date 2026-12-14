import type { Product, SellerType } from '../model/types';
import styles from './ProductCard.module.css';
import { useRef, useState } from 'react';
import { useQuickView } from '../api/hooks';
import { ProductQuickView } from './ProductQuickView';
import { useAddCartItem } from '@/entities/cart';
import { useWishlist } from '@/entities/wishlist/model/useWishlist';
import { Button } from '@/shared/ui';

const priceFormat = new Intl.NumberFormat('uk-UA', {
  style: 'currency',
  currency: 'UAH',
  maximumFractionDigits: 0,
});

const SELLER_LABEL: Record<SellerType, string> = {
  marketplace: 'From marketplace',
  company: 'From a company',
  fop: 'From a private seller',
};

interface ProductCardProps {
  product: Product;
  layout?: 'grid' | 'list';
}

export function ProductCard({ product, layout = 'grid' }: ProductCardProps) {
  const [hovered, setHovered] = useState(false);
  const { data, isLoading, isError, refetch } = useQuickView(product.id, hovered);
  const addToCart = useAddCartItem();
  const { add, remove, isSaved } = useWishlist();
  const saved = isSaved(product.id);
  const imageUrl = product.imageUrl ?? data?.imageUrls[0];

  const cardRef = useRef<HTMLDivElement>(null);
  const [openUp, setOpenUp] = useState(false);

  const EXTRAS_SPACE = 200;

  function Open() {
    const rect = cardRef.current?.getBoundingClientRect();
    if (rect) {
      const spaceBelow = window.innerHeight - rect.bottom;
      setOpenUp(spaceBelow < EXTRAS_SPACE && rect.top > EXTRAS_SPACE);
    }
    setHovered(true);
  }

  function toggleWishlist() {
    if (saved) {
      remove(product.id);
    } else {
      add(product);
    }
  }

  const cls = layout === 'list' ? `${styles.card} ${styles.list}` : styles.card;

  return (
    <div className={styles.slot}>
      <div
        className={`${styles.backdrop} ${hovered ? styles.backdropOpen : ''}`}
        onMouseEnter={() => setHovered(false)}
        aria-hidden="true"
      />
      <article
        className={`${cls} ${hovered ? styles.expanded : ''} ${openUp ? styles.up : ''}`}
        onMouseEnter={() => Open()}
        onMouseLeave={() => setHovered(false)}
        onFocus={() => Open()}
        onBlur={() => setHovered(false)}
        ref={cardRef}
      >
        <button
          type="button"
          className={styles.favoriteButton}
          onClick={toggleWishlist}
          aria-label={saved ? 'Remove from wishlist' : 'Add to wishlist'}
          aria-pressed={saved}
        >
          {saved ? '♥' : '♡'}
        </button>

        {imageUrl ? (
          <img className={styles.image} src={imageUrl} alt={product.title} loading="lazy" />
        ) : (
          <div className={styles.image} aria-hidden="true" />
        )}

        <div className={styles.info}>
          <h3 className={styles.title}>{product.title}</h3>
          <p className={styles.meta}>
            {[product.brand, product.condition === 'used' ? 'Used' : 'New']
              .filter(Boolean)
              .join(' · ')}
          </p>
          <p className={styles.price}>{priceFormat.format(product.price)}</p>
          <span className={styles.badge}>{SELLER_LABEL[product.sellerType]}</span>

          <Button
            variant="primary"
            disabled={product.stockQuantity <= 0 || addToCart.isPending}
            onClick={() =>
              addToCart.mutate({
                productId: product.id,
                quantity: 1,
              })
            }
          >
            {product.stockQuantity <= 0
              ? 'Out of stock'
              : addToCart.isPending
                ? 'Adding...'
                : addToCart.isSuccess
                  ? 'Added'
                  : 'Add to cart'}
          </Button>

          {addToCart.isError && (
            <p role="alert">Could not add product to cart.</p>
          )}
        </div>

        <div className={styles.extras}>
          <ProductQuickView
            data={data}
            isLoading={isLoading}
            isError={isError}
            refetch={refetch}
          />
        </div>
      </article>
    </div>
  );
}
