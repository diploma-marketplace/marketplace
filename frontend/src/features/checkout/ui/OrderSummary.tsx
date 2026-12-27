import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { formatPrice } from '@/shared/lib';
import type { CheckoutCart } from '../api/checkoutApi';
import styles from './Checkout.module.css';

interface OrderSummaryProps {
  cart: CheckoutCart;
  children: ReactNode;
}

export function OrderSummary({ cart, children }: OrderSummaryProps) {
  const { t } = useTranslation();

  return (
    <aside className={[styles.card, styles.summary].join(' ')} aria-labelledby="summary-title">
      <h2 id="summary-title" className={styles.cardTitle}>
        {t('checkout.summaryTitle')}
      </h2>

      {cart.sellerGroups.map((group) => (
        <div key={group.sellerId} className={styles.group}>
          <p className={styles.hint}>{group.sellerDisplayName}</p>
          {group.items.map((item) => (
            <div key={item.productId} className={styles.row}>
              <span>
                {item.productTitle}
                <span className={styles.hint}>
                  {t('checkout.quantity', { quantity: item.quantity })}
                </span>
              </span>
              <strong>{formatPrice(item.lineTotalUah)}</strong>
            </div>
          ))}
        </div>
      ))}

      <div className={styles.row}>
        <span>{t('checkout.total', { quantity: cart.totalItemsCount })}</span>
        <strong className={styles.total}>{formatPrice(cart.totalAmountUah)}</strong>
      </div>

      {children}
    </aside>
  );
}
