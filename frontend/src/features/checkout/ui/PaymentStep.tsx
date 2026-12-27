import { useTranslation } from 'react-i18next';
import type { PaymentMethod } from '../api/checkoutApi';
import { OptionCards } from './OptionCards';
import styles from './Checkout.module.css';

const METHODS: PaymentMethod[] = ['TestCard', 'CashOnDelivery'];

interface PaymentStepProps {
  method: PaymentMethod;
  onChange: (method: PaymentMethod) => void;
}

export function PaymentStep({ method, onChange }: PaymentStepProps) {
  const { t } = useTranslation();

  return (
    <section className={styles.card} aria-labelledby="payment-title">
      <h2 id="payment-title" className={styles.cardTitle}>
        {t('checkout.step', { number: 2 })} · {t('checkout.paymentTitle')}
      </h2>
      <OptionCards
        column
        name="paymentMethod"
        legend={t('checkout.paymentTitle')}
        value={method}
        onChange={onChange}
        options={METHODS.map((id) => ({
          value: id,
          title: t(`checkout.payment.${id}.title`),
          hint: t(`checkout.payment.${id}.hint`),
        }))}
      />
    </section>
  );
}
