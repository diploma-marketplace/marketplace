import { createContext } from 'react';

export interface CartModalContextValue {
  isOpen: boolean;
  open: () => void;
  close: () => void;
}

export const CartModalContext =
  createContext<CartModalContextValue | null>(null);