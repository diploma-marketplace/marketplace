import { useContext } from 'react';
import { CartModalContext } from './cart-modal.context';

export function useCartModal() {
  const context = useContext(CartModalContext);

  if (!context) {
    throw new Error(
      'useCartModal must be used within CartModalProvider',
    );
  }

  return context;
}