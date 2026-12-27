import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Button } from '@/shared/ui';
import { formatPrice } from '@/shared/lib';
import type { Order } from '../api/checkoutApi';
import { isPaid, isPayable } from '../model/useCheckout';
import styles from './Checkout.module.css';

interface PlacedOrdersProps {
  orders: Order[];
  onPay: () => void;
}

/** Confirmation screen; also the way back to orders that are still unpaid. */
export function PlacedOrders({ orders, onPay }: PlacedOrdersProps) {
  const { t } = useTranslation();
  const unpaid = orders.some(isPayable);

  const stateOf = (order: Order) => {
    if (order.status === 'Cancelled') return t('checkout.placed.cancelled');
    if (isPaid(order)) return t('checkout.placed.paid');
    if (order.paymentMethod === 'CashOnDelivery') return t('checkout.placed.onDelivery');
    return t('checkout.placed.unpaid');
  };

  return (
    <section className={[styles.card, styles.placed].join(' ')} aria-labelledby="placed-title">
      <h2 id="placed-title" className={styles.cardTitle}>
        {t(unpaid ? 'checkout.placed.awaitingTitle' : 'checkout.placed.title')}
      </h2>

      {orders.map((order) => (
        <div key={order.id} className={styles.row}>
          <span>
            <Link to={`/orders/${order.id}`} className={styles.textLink}>
              {t('checkout.placed.order', { number: order.orderNumber })}
            </Link>
            <span className={styles.hint}>
              {order.sellerName} · {stateOf(order)}
            </span>
          </span>
          <strong>{formatPrice(order.totalAmountUah)}</strong>
        </div>
      ))}

      {unpaid && (
        <Button variant="primary" onClick={onPay}>
          {t('checkout.goToPayment')}
        </Button>
      )}
      <Link to="/profile#orders" className={unpaid ? styles.textLink : styles.primaryLink}>
        {t('checkout.orderHistory')}
      </Link>
      <Link to="/catalog" className={styles.textLink}>
        {t('checkout.continueShopping')}
      </Link>
    </section>
  );
}
