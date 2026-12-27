import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Button } from '@/shared/ui';
import { ApiError } from '@/shared/api';
import type { CheckoutCart, DeliveryMethod, PaymentMethod } from '../api/checkoutApi';
import { errorKey } from '../model/errorKey';
import { useCreateOrders } from '../model/useCheckout';
import { validateShipping, type ShippingErrors, type ShippingField } from '../model/validation';
import { DeliveryStep } from './DeliveryStep';
import { PaymentStep } from './PaymentStep';
import { OrderSummary } from './OrderSummary';
import styles from './Checkout.module.css';

interface CheckoutFormProps {
  userId: number;
  cart: CheckoutCart;
  defaults: { fullName: string; phone: string };
  onCreated: (orderIds: number[], paymentMethod: PaymentMethod) => void;
}

export function CheckoutForm({ userId, cart, defaults, onCreated }: CheckoutFormProps) {
  const { t } = useTranslation();
  const createOrders = useCreateOrders(userId);
  const [deliveryMethod, setDeliveryMethod] = useState<DeliveryMethod>('Courier');
  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod>('TestCard');
  const [errors, setErrors] = useState<ShippingErrors>({});
  // untouched fields follow the profile, which may arrive after the first render
  const [draft, setDraft] = useState<Partial<Record<ShippingField, string>>>({});

  const values: Record<ShippingField, string> = {
    recipientFullName: defaults.fullName,
    recipientPhone: defaults.phone,
    city: '',
    addressOrBranch: '',
    notes: '',
    ...draft,
  };

  const change = (field: ShippingField, value: string) => {
    setDraft((current) => ({ ...current, [field]: value }));
    setErrors((current) => ({ ...current, [field]: undefined }));
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    const found = validateShipping(values);
    setErrors(found);
    const invalid = Object.keys(found)[0];
    if (invalid) {
      (event.currentTarget as HTMLFormElement)
        .querySelector<HTMLInputElement>(`[name="${invalid}"]`)
        ?.focus();
      return;
    }

    createOrders.mutate(
      {
        paymentMethod,
        shipping: {
          deliveryMethod,
          recipientFullName: values.recipientFullName.trim(),
          recipientPhone: values.recipientPhone.trim(),
          city: values.city.trim(),
          addressOrBranch: values.addressOrBranch.trim(),
          notes: values.notes.trim() || null,
        },
      },
      {
        onSuccess: ({ orders }) =>
          onCreated(
            orders.map((order) => order.id),
            paymentMethod,
          ),
        onError: (error) => {
          if (!(error instanceof ApiError)) return;
          // backend keys look like "shipping.recipientPhone"
          const fromServer: ShippingErrors = {};
          for (const key of Object.keys(error.fieldErrors)) {
            const name = key.split('.').pop() as ShippingField;
            if (name in values) fromServer[name] = 'checkout.errors.invalid';
          }
          setErrors(fromServer);
        },
      },
    );
  };

  return (
    <form className={styles.layout} onSubmit={submit} noValidate>
      <div className={styles.steps}>
        <DeliveryStep
          method={deliveryMethod}
          values={values}
          errors={errors}
          onMethodChange={setDeliveryMethod}
          onChange={change}
        />
        <PaymentStep method={paymentMethod} onChange={setPaymentMethod} />
      </div>

      <OrderSummary cart={cart}>
        {createOrders.isError && (
          <p className={styles.error} role="alert">
            {t(errorKey(createOrders.error))}
          </p>
        )}
        <Button
          variant="primary"
          type="submit"
          className={styles.submit}
          disabled={createOrders.isPending}
        >
          {createOrders.isPending
            ? t('checkout.creating')
            : t(paymentMethod === 'TestCard' ? 'checkout.goToPayment' : 'checkout.placeOrder')}
        </Button>
      </OrderSummary>
    </form>
  );
}
