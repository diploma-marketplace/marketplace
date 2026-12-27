import { useEffect, useRef } from 'react';
import { useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useAuth } from '@/features/auth';
import { OrderList } from '@/features/orders';
import { ProfileSection } from './ProfileSection';

export function OrdersSection() {
  const { t } = useTranslation();
  const { session } = useAuth();
  const { hash } = useLocation();
  const anchor = useRef<HTMLDivElement>(null);

  // the router does not scroll to "#orders" by itself
  useEffect(() => {
    if (hash === '#orders') anchor.current?.scrollIntoView();
  }, [hash]);

  if (!session) return null;

  return (
    <div id="orders" ref={anchor} style={{ scrollMarginTop: 'var(--header-height)' }}>
      <ProfileSection title={t('orders.title')}>
        <OrderList userId={session.userId} />
      </ProfileSection>
    </div>
  );
}
