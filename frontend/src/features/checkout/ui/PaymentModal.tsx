import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Button, Modal } from '@/shared/ui';
import { formatPrice } from '@/shared/lib';
import type { Order } from '../api/checkoutApi';
import { errorKey } from '../model/errorKey';
import { isPayable, usePayOrders } from '../model/useCheckout';
import styles from './Checkout.module.css';

interface PaymentModalProps {
  userId: number;
  orders: Order[];
  onClose: () => void;
}

export function PaymentModal({ userId, orders, onClose }: PaymentModalProps) {
  const { t } = useTranslation();
  const payment = usePayOrders(userId);
  // the outcome stays on screen until the buyer picks what to do next
  const [outcome, setOutcome] = useState<'paid' | 'failed' | null>(null);

  const payable = orders.filter(isPayable);
  const total = payable.reduce((sum, order) => sum + order.totalAmountUah, 0);
  const numbers = orders.map((order) => order.orderNumber).join(', ');
  const busy = payment.isPending;

  const pay = (success: boolean) =>
    payment.mutate(
      { orders: payable, success },
      { onSuccess: (paid) => setOutcome(paid ? 'paid' : 'failed') },
    );

  const retry = () => {
    payment.reset();
    setOutcome(null);
  };

  const title =
    outcome === 'paid'
      ? t('checkout.modal.successTitle')
      : outcome === 'failed'
        ? t('checkout.modal.failureTitle')
        : t('checkout.modal.title');

  return (
    <Modal
      open
      onClose={() => {
        if (!busy) onClose();
      }}
      title={title}
      size="md"
      variant="form"
      visibleTitle
      closable
      closeLabel={t('checkout.modal.close')}
    >
      <div className={styles.modalBody} aria-live="polite">
        {outcome === 'paid' && (
          <>
            <p>{t('checkout.modal.successText', { numbers })}</p>
            <Link to="/profile#orders" className={styles.primaryLink}>
              {t('checkout.orderHistory')}
            </Link>
            <Link to="/catalog" className={styles.textLink}>
              {t('checkout.continueShopping')}
            </Link>
          </>
        )}

        {outcome === 'failed' && (
          <>
            <p className={styles.error}>{t('checkout.modal.failureText', { numbers })}</p>
            <div className={styles.actions}>
              <Button variant="danger" onClick={onClose}>
                {t('checkout.modal.later')}
              </Button>
              <Button variant="primary" onClick={retry}>
                {t('checkout.modal.retry')}
              </Button>
            </div>
          </>
        )}

        {outcome === null && (
          <>
            <p className={styles.hint}>{t('checkout.modal.testMode')}</p>
            <div className={styles.row}>
              <span>
                {t('checkout.modal.amount')}
                <span className={styles.hint}>{numbers}</span>
              </span>
              <strong className={styles.total}>{formatPrice(total)}</strong>
            </div>
            {payment.isError && (
              <p className={styles.error} role="alert">
                {t(errorKey(payment.error))}
              </p>
            )}
            <div className={styles.actions}>
              <Button
                variant="danger"
                disabled={busy || !payable.length}
                onClick={() => pay(false)}
              >
                {t('checkout.modal.simulateError')}
              </Button>
              <Button
                variant="primary"
                disabled={busy || !payable.length}
                onClick={() => pay(true)}
              >
                {t('checkout.modal.simulateSuccess')}
              </Button>
            </div>
            {busy && <p className={styles.hint}>{t('checkout.modal.processing')}</p>}
          </>
        )}
      </div>
    </Modal>
  );
}
