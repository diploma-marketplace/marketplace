
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  useCart,
  useUpdateCartQuantity,
  useRemoveCartItem,
  useClearCart,
} from '@/entities/cart';
import { Button } from '@/shared/ui';
import { useCartModal } from '@/features/cart-modal';
import styles from './CartPage.module.css';

const priceFormat = new Intl.NumberFormat('uk-UA', {
  style: 'currency',
  currency: 'UAH',
  maximumFractionDigits: 0,
});

export function CartPage() {
  const { t } = useTranslation();
  const { close } = useCartModal();

  const { data, isPending, isError, refetch } = useCart();
  const updateQuantity = useUpdateCartQuantity();
  const removeItem = useRemoveCartItem();
  const clearCart = useClearCart();

  if (isPending) {
    return <div className={styles.page}>{t('cart.loading')}</div>;
  }

  if (isError || !data) {
    return (
      <div className={styles.page} role="alert">
        <h1>{t('cart.title')}</h1>
        <p>{t('cart.loadError')}</p>
        <Button variant="primary" onClick={() => refetch()}>
          {t('cart.tryAgain')}
        </Button>
      </div>
    );
  }

  if (data.sellerGroups.length === 0) {
    return (
      <div className={styles.page}>
        <h1>{t('cart.title')}</h1>
        <div className={styles.empty}>
          <p>{t('cart.empty')}</p>
          <Link to="/catalog" onClick={close}>
            {t('cart.goToCatalog')}
          </Link>
        </div>
      </div>
    );
  }

  return (
    <div className={styles.page}>
      <div className={styles.heading}>
        <h1>{t('cart.title')}</h1>
        <Button
          variant="ghost"
          onClick={() => clearCart.mutate()}
          disabled={clearCart.isPending}
        >
          {clearCart.isPending
            ? t('cart.clearing')
            : t('cart.clearCart')}
        </Button>
      </div>

      <div className={styles.groups}>
        {data.sellerGroups.map((group) => (
          <section className={styles.group} key={group.sellerId}>
            <h2>{t(`cart.sellerTypes.${group.sellerType}`)}</h2>

            {group.items.map((item) => (
              <article className={styles.item} key={item.productId}>
                {item.imageUrl ? (
                  <img
                    className={styles.image}
                    src={item.imageUrl}
                    alt={item.productTitle}
                  />
                ) : (
                  <div className={styles.imagePlaceholder} />
                )}

                <div className={styles.details}>
                  <h3>{item.productTitle}</h3>
                  <p>{priceFormat.format(item.unitPriceUah)}</p>
                  <p className={styles.stock}>
                    {t('cart.available')}: {item.availableStock}
                  </p>
                </div>

                <div className={styles.actions}>
                  <strong>{priceFormat.format(item.lineTotalUah)}</strong>

                  <div className={styles.quantity}>
                    <Button
                      variant="secondary"
                      disabled={
                        item.quantity <= 1 || updateQuantity.isPending
                      }
                      onClick={() =>
                        updateQuantity.mutate({
                          productId: item.productId,
                          quantity: item.quantity - 1,
                        })
                      }
                    >
                      −
                    </Button>

                    <span>{item.quantity}</span>

                    <Button
                      variant="secondary"
                      disabled={
                        item.quantity >= item.availableStock ||
                        updateQuantity.isPending
                      }
                      onClick={() =>
                        updateQuantity.mutate({
                          productId: item.productId,
                          quantity: item.quantity + 1,
                        })
                      }
                    >
                      +
                    </Button>
                  </div>

                  <Button
                    variant="ghost"
                    disabled={removeItem.isPending}
                    onClick={() => removeItem.mutate(item.productId)}
                  >
                    {t('cart.remove')}
                  </Button>
                </div>
              </article>
            ))}

            <p className={styles.subtotal}>
              {t('cart.sellerSubtotal')}:{' '}
              {priceFormat.format(group.groupSubtotalUah)}
            </p>
          </section>
        ))}
      </div>

      <section className={styles.total}>
        <p>
          {t('cart.items')}: {data.totalItemsCount}
        </p>
        <h2>
          {t('cart.total')}: {priceFormat.format(data.totalAmountUah)}
        </h2>
      </section>

      {(updateQuantity.isError ||
        removeItem.isError ||
        clearCart.isError) && (
        <p role="alert" className={styles.error}>
          {t('cart.updateError')}
        </p>
      )}

      <Link to="/catalog" onClick={close}>
        {t('cart.continueShopping')}
      </Link>
    </div>
  );
}
