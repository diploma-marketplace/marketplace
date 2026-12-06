import { useMemo, useState, type ReactNode } from 'react';
import {
  CartModalContext,
  type CartModalContextValue,
} from './cart-modal.context';

export function CartModalProvider({ children }: { children: ReactNode }) {
  const [isOpen, setIsOpen] = useState(false);

  const value = useMemo<CartModalContextValue>(
    () => ({
      isOpen,
      open: () => setIsOpen(true),
      close: () => setIsOpen(false),
    }),
    [isOpen],
  );

  return (
    <CartModalContext value={value}>
      {children}
    </CartModalContext>
  );
}