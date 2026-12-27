import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Button } from '@/shared/ui';
import { formatPrice } from '@/shared/lib';
import { isPayable, PaymentModal } from '@/features/checkout';
import type { OrderDetails } from '../api/ordersApi';
import { formatDate } from '../model/formatDate';
import { StatusBadge } from './StatusBadge';
import styles from './Orders.module.css';

interface OrderViewProps {
  userId: number;
  order: OrderDetails;
}

export function OrderView({ userId, order }: OrderViewProps) {
  const { t, i18n } = useTranslation();
  const [paying, setPaying] = useState(false);
  const canPay = order.buyerId === userId && isPayable(order);

  const facts: [string, string][] = [
    [t('orders.date'), formatDate(order.createdAt, i18n.language)],
    [t('orders.seller'), order.sellerName],
    [t('orders.paymentMethod'), t(`checkout.payment.${order.paymentMethod}.title`)],
    [t('orders.paymentState'), t(`orders.payment.${order.paymentStatus}`)],
    [t('orders.deliveryTo'), order.shipping.addressOrBranch],
  ];
  if (order.trackingNumber) facts.push([t('orders.tracking'), order.trackingNumber]);

  return (
    <div className={styles.card}>
      <div className={styles.heading}>
        <h1>{t('orders.number', { number: order.orderNumber })}</h1>
        <StatusBadge status={order.status} />
      </div>

      <dl className={styles.facts}>
        {facts.map(([label, value]) => (
          <div key={label}>
            <dt className={styles.muted}>{label}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>

      <ul className={styles.list}>
        {order.items.map((item) => (
          <li key={item.productId} className={styles.item}>
            {item.productImageUrl ? (
              <img src={item.productImageUrl} alt="" />
            ) : (
              <span className={styles.noImage} />
            )}
            <span>
              <Link to={`/product/${item.productId}`}>{item.productTitle}</Link>
              <span className={styles.muted}>
                {item.quantity} × {formatPrice(item.unitPriceUah)}
              </span>
            </span>
            <strong>{formatPrice(item.lineTotalUah)}</strong>
          </li>
        ))}
      </ul>

      <p className={styles.total}>
        {t('orders.total')} <strong>{formatPrice(order.totalAmountUah)}</strong>
      </p>

      {canPay && (
        <Button variant="primary" onClick={() => setPaying(true)}>
          {t('checkout.goToPayment')}
        </Button>
      )}
      {paying && <PaymentModal userId={userId} orders={[order]} onClose={() => setPaying(false)} />}
    </div>
  );
}
