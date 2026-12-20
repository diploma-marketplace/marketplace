import { useSyncExternalStore } from 'react';
import type { Product } from '@/entities/product';
import {
  addWishlistProduct,
  getWishlist,
  removeWishlistProduct,
} from '../api/wishlistStorage';

const STORAGE_EVENT = 'wishlist-updated';

function subscribe(callback: () => void) {
  window.addEventListener(STORAGE_EVENT, callback);

  return () => {
    window.removeEventListener(STORAGE_EVENT, callback);
  };
}

function getSnapshot() {
  return JSON.stringify(getWishlist());
}

function notifyWishlistChanged() {
  window.dispatchEvent(new Event(STORAGE_EVENT));
}

export function useWishlist() {
  const snapshot = useSyncExternalStore(
    subscribe,
    getSnapshot,
    () => '[]',
  );

  const products = JSON.parse(snapshot) as Product[];

  function add(product: Product) {
    addWishlistProduct(product);
    notifyWishlistChanged();
  }

  function remove(productId: number) {
    removeWishlistProduct(productId);
    notifyWishlistChanged();
  }

  function isSaved(productId: number) {
    return products.some((product) => product.id === productId);
  }

  return { products, add, remove, isSaved };
}