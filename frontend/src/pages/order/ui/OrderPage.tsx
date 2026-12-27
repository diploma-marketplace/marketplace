import { type ReactNode } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { OrderView, useOrderDetails } from '@/features/orders';
import { errorKey } from '@/features/checkout';
import { useAuth, useAuthModal } from '@/features/auth';
import { NotFoundPage } from '@/pages/errors';
import { Button, ErrorState, Skeleton } from '@/shared/ui';
import styles from './OrderPage.module.css';

export function OrderPage() {
  const { t } = useTranslation();
  const { status, session } = useAuth();
  const { openLogin } = useAuthModal();
  const orderId = Number(useParams().id);
  const valid = Number.isInteger(orderId) && orderId > 0;
  const order = useOrderDetails(valid ? session?.userId : undefined, orderId);

  const layout = (content: ReactNode) => (
    <main className={styles.page}>
      <Link to="/profile#orders">← {t('orders.back')}</Link>
      {content}
    </main>
  );

  if (!valid) return <NotFoundPage />;
  if (status === 'loading') return layout(<Skeleton height={320} />);

  if (!session) {
    return layout(
      <>
        <p>{t('orders.loginRequired')}</p>
        <div>
          <Button variant="primary" onClick={openLogin}>
            {t('header.login')}
          </Button>
        </div>
      </>,
    );
  }

  if (order.isPending) return layout(<Skeleton height={320} />);

  if (order.isError) {
    return layout(
      <ErrorState
        message={t(errorKey(order.error))}
        onRetry={() => void order.refetch()}
        isRetrying={order.isFetching}
      />,
    );
  }

  return layout(<OrderView userId={session.userId} order={order.data} />);
}
