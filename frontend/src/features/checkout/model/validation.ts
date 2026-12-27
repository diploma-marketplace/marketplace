import type { ShippingDetails } from '../api/checkoutApi';

export type ShippingField = Exclude<keyof ShippingDetails, 'deliveryMethod'>;
export type ShippingErrors = Partial<Record<ShippingField, string>>;

// Same limits as ShippingDetailsDto on the backend.
export const LIMITS: Record<ShippingField, number> = {
  recipientFullName: 150,
  recipientPhone: 32,
  city: 120,
  addressOrBranch: 300,
  notes: 500,
};

// Digits, spaces and + ( ) - . with at least one digit, like .NET [Phone].
const PHONE = /^\+?[\d\s().-]*\d[\d\s().-]*$/;

/** Returns i18n keys, not messages. */
export function validateShipping(values: Record<ShippingField, string>): ShippingErrors {
  const errors: ShippingErrors = {};
  const name = values.recipientFullName.trim();
  const phone = values.recipientPhone.trim();

  if (!name) errors.recipientFullName = 'checkout.errors.required';
  else if (name.length < 2) errors.recipientFullName = 'checkout.errors.nameShort';
  if (!phone) errors.recipientPhone = 'checkout.errors.required';
  else if (!PHONE.test(phone)) errors.recipientPhone = 'checkout.errors.phone';
  if (!values.city.trim()) errors.city = 'checkout.errors.required';
  if (!values.addressOrBranch.trim()) errors.addressOrBranch = 'checkout.errors.required';

  return errors;
}
