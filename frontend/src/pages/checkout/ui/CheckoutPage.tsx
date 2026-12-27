import { useState, type ReactNode } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  CheckoutForm,
  PaymentModal,
  PlacedOrders,
  errorKey,
  useCheckoutCart,
  useOrders,
} from '@/features/checkout';
import { useAuth, useAuthModal } from '@/features/auth';
import { useMyProfile } from '@/features/profile/model/useMyProfile';
import { Button, EmptyState, ErrorState, Skeleton } from '@/shared/ui';
import styles from './CheckoutPage.module.css';

// "?orders=12,13" keeps created orders reachable after a reload, when the cart is already empty
const parseIds = (raw: string | null) => [
  ...new Set(
    (raw ?? '')
      .split(',')
      .map(Number)
      .filter((id) => Number.isInteger(id) && id > 0),
  ),
];

export function CheckoutPage() {
  const { t } = useTranslation();
  const { status, session } = useAuth();
  const { openLogin } = useAuthModal();
  const [params, setParams] = useSearchParams();
  const [paying, setPaying] = useState(false);

  const userId = session?.userId;
  const isBuyer = session?.role === 'User';
  const orderIds = parseIds(params.get('orders'));
  const placed = orderIds.length > 0;

  const cart = useCheckoutCart(userId, isBuyer && !placed);
  const orderQueries = useOrders(userId, isBuyer ? orderIds : []);
  const profile = useMyProfile();

  const layout = (content: ReactNode) => (
    <main className={styles.page}>
      <h1 className={styles.title}>{t('checkout.title')}</h1>
      {content}
    </main>
  );
  const loading = layout(<Skeleton height={320} />);

  if (status === 'loading') return loading;

  if (!session) {
    return layout(
      <>
        <p>{t('checkout.loginRequired')}</p>
        <div>
          <Button variant="primary" onClick={openLogin}>
            {t('header.login')}
          </Button>
        </div>
      </>,
    );
  }

  if (!isBuyer) return layout(<p>{t('checkout.errors.BUYER_ROLE_REQUIRED')}</p>);

  if (placed) {
    const failed = orderQueries.find((query) => query.isError && !query.data);
    if (failed) {
      return layout(
        <ErrorState
          message={t(errorKey(failed.error))}
          onRetry={() => orderQueries.forEach((query) => void query.refetch())}
        />,
      );
    }

    const orders = orderQueries.flatMap((query) => (query.data ? [query.data] : []));
    if (orders.length < orderIds.length) return loading;

    return layout(
      <>
        <PlacedOrders orders={orders} onPay={() => setPaying(true)} />
        {paying && (
          <PaymentModal userId={session.userId} orders={orders} onClose={() => setPaying(false)} />
        )}
      </>,
    );
  }

  if (cart.isPending) return loading;

  if (cart.isError) {
    return layout(
      <ErrorState
        message={t(errorKey(cart.error))}
        onRetry={() => void cart.refetch()}
        isRetrying={cart.isFetching}
      />,
    );
  }

  if (cart.data.sellerGroups.length === 0) {
    return layout(
      <>
        <EmptyState title={t('checkout.errors.CART_EMPTY')} />
        <Link to="/catalog">{t('checkout.continueShopping')}</Link>
      </>,
    );
  }

  return layout(
    <CheckoutForm
      userId={session.userId}
      cart={cart.data}
      defaults={{
        fullName: profile.data?.fullName ?? session.fullName,
        phone: profile.data?.phoneNumber ?? '',
      }}
      onCreated={(ids, paymentMethod) => {
        setParams({ orders: ids.join(',') }, { replace: true });
        // cash on delivery has no payment step: the confirmation screen is the last one
        setPaying(paymentMethod === 'TestCard');
      }}
    />,
  );
}
