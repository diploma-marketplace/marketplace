import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAddCartItem } from '@/entities/cart';
import type { Product } from '@/entities/product';
import { useWishlist } from '@/entities/wishlist/model/useWishlist';
import { Button } from '@/shared/ui';
import styles from './WishlistSidebar.module.css';

const priceFormat = new Intl.NumberFormat('uk-UA', {
  style: 'currency',
  currency: 'UAH',
  maximumFractionDigits: 0,
});

export function WishlistSidebar() {
  const { t } = useTranslation();
  const { products, remove } = useWishlist();
  const addToCart = useAddCartItem();
  const [movingId, setMovingId] = useState<number | null>(null);

  async function moveToCart(productId: number) {
    setMovingId(productId);

    try {
      await addToCart.mutateAsync({
        productId,
        quantity: 1,
      });

      remove(productId);
    } catch (error) {
      console.error('Could not move product to cart:', error);
    } finally {
      setMovingId(null);
    }
  }

  return (
    <aside className={styles.sidebar}>
      <h2 className={styles.title}>{t('wishlist.title')}</h2>

      {products.length === 0 ? (
        <p className={styles.empty}>{t('wishlist.empty')}</p>
      ) : (
        <div className={styles.list}>
          {products.map((product: Product) => (
            <article className={styles.item} key={product.id}>
              {product.imageUrl ? (
                <img
                  className={styles.image}
                  src={product.imageUrl}
                  alt={product.title}
                />
              ) : (
                <div className={styles.imagePlaceholder} />
              )}

              <div className={styles.info}>
                <h3 className={styles.productTitle}>{product.title}</h3>
                <p className={styles.price}>
                  {priceFormat.format(product.price)}
                </p>
              </div>

              <Button
                variant="primary"
                disabled={product.stockQuantity <= 0 || movingId !== null}
                onClick={() => moveToCart(product.id)}
              >
                {movingId === product.id
                  ? t('wishlist.moving')
                  : t('wishlist.moveToCart')}
              </Button>

              <Button
                variant="ghost"
                disabled={movingId !== null}
                onClick={() => remove(product.id)}
              >
                {t('wishlist.remove')}
              </Button>
            </article>
          ))}
        </div>
      )}
    </aside>
  );
}