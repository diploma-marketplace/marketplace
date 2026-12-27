import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { EmptyState, ErrorState, Pagination, Select, Skeleton } from '@/shared/ui';
import { formatPrice } from '@/shared/lib';
import { errorKey, type OrderStatus } from '@/features/checkout';
import { PAGE_SIZE } from '../api/ordersApi';
import { useMyOrders } from '../model/useOrderHistory';
import { formatDate } from '../model/formatDate';
import { StatusBadge } from './StatusBadge';
import styles from './Orders.module.css';

const STATUSES: OrderStatus[] = [
  'Created',
  'Paid',
  'ConfirmedBySeller',
  'Shipped',
  'Delivered',
  'Completed',
  'Cancelled',
  'Returned',
];

export function OrderList({ userId }: { userId: number }) {
  const { t, i18n } = useTranslation();
  const [status, setStatus] = useState<OrderStatus | ''>('');
  const [page, setPage] = useState(1);
  const orders = useMyOrders(userId, page, status);

  const renderList = () => {
    if (orders.isPending) return <Skeleton height={160} />;
    if (orders.isError) {
      return (
        <ErrorState
          message={t(errorKey(orders.error))}
          onRetry={() => void orders.refetch()}
          isRetrying={orders.isFetching}
        />
      );
    }
    if (orders.data.items.length === 0) {
      return <EmptyState title={t(status ? 'orders.emptyFiltered' : 'orders.empty')} />;
    }

    return (
      <ul className={styles.list} aria-busy={orders.isFetching}>
        {orders.data.items.map((order) => (
          <li key={order.id}>
            <Link to={`/orders/${order.id}`} className={styles.order}>
              <span>
                <strong>{t('orders.number', { number: order.orderNumber })}</strong>
                <span className={styles.muted}>
                  {formatDate(order.createdAt, i18n.language)} · {order.sellerName} ·{' '}
                  {t('orders.itemsCount', { quantity: order.totalItemsCount })}
                </span>
              </span>
              <span className={styles.end}>
                <strong>{formatPrice(order.totalAmountUah)}</strong>
                <span className={styles.muted}>{t(`orders.payment.${order.paymentStatus}`)}</span>
                <StatusBadge status={order.status} />
              </span>
            </Link>
          </li>
        ))}
      </ul>
    );
  };

  return (
    <div className={styles.root}>
      <div className={styles.filter}>
        <Select
          label={t('orders.filter')}
          value={status}
          placeholder={t('orders.allStatuses')}
          options={STATUSES.map((value) => ({ value, label: t(`orders.status.${value}`) }))}
          onChange={(event) => {
            setStatus(event.target.value as OrderStatus | '');
            setPage(1);
          }}
        />
      </div>

      {renderList()}

      {orders.data && (
        <Pagination
          compact
          page={page}
          pageCount={Math.ceil(orders.data.totalCount / PAGE_SIZE)}
          onChange={setPage}
        />
      )}
    </div>
  );
}
