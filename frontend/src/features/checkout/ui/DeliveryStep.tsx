import { useTranslation } from 'react-i18next';
import { TextField, Textarea } from '@/shared/ui';
import type { DeliveryMethod } from '../api/checkoutApi';
import { LIMITS, type ShippingErrors, type ShippingField } from '../model/validation';
import { OptionCards } from './OptionCards';
import styles from './Checkout.module.css';

const METHODS: DeliveryMethod[] = ['Courier', 'PostOffice', 'Pickup'];

interface DeliveryStepProps {
  method: DeliveryMethod;
  values: Record<ShippingField, string>;
  errors: ShippingErrors;
  onMethodChange: (method: DeliveryMethod) => void;
  onChange: (field: ShippingField, value: string) => void;
}

export function DeliveryStep({
  method,
  values,
  errors,
  onMethodChange,
  onChange,
}: DeliveryStepProps) {
  const { t } = useTranslation();

  const field = (name: ShippingField, label: string) => ({
    name,
    label,
    value: values[name],
    maxLength: LIMITS[name],
    visibleLabel: true,
    error: errors[name] ? t(errors[name]) : undefined,
    onChange: (event: { target: { value: string } }) => onChange(name, event.target.value),
  });

  return (
    <section className={styles.card} aria-labelledby="delivery-title">
      <h2 id="delivery-title" className={styles.cardTitle}>
        {t('checkout.step', { number: 1 })} · {t('checkout.deliveryTitle')}
      </h2>

      <OptionCards
        name="deliveryMethod"
        legend={t('checkout.deliveryMethod')}
        value={method}
        onChange={onMethodChange}
        options={METHODS.map((id) => ({
          value: id,
          title: t(`checkout.delivery.${id}.title`),
          hint: t(`checkout.delivery.${id}.hint`),
        }))}
      />

      <h3 className={styles.subtitle}>{t('checkout.recipientTitle')}</h3>
      <div className={styles.fields}>
        <TextField
          {...field('recipientFullName', t('checkout.fields.fullName'))}
          autoComplete="name"
        />
        <TextField
          {...field('recipientPhone', t('checkout.fields.phone'))}
          type="tel"
          autoComplete="tel"
          placeholder="+380"
        />
        <TextField {...field('city', t('checkout.fields.city'))} autoComplete="address-level2" />
        <TextField
          {...field('addressOrBranch', t(`checkout.delivery.${method}.addressLabel`))}
          autoComplete={method === 'Courier' ? 'street-address' : 'off'}
        />
        <div className={styles.wide}>
          <Textarea {...field('notes', t('checkout.fields.notes'))} rows={2} />
        </div>
      </div>
    </section>
  );
}
