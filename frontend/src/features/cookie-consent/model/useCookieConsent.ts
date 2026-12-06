import { useCallback, useSyncExternalStore } from 'react';

export type CookieConsent = 'accepted' | 'rejected' | null;

const STORAGE_KEY = 'cookie-consent';
const listeners = new Set<() => void>();

function read(): CookieConsent {
  try {
    const value = localStorage.getItem(STORAGE_KEY);
    return value === 'accepted' || value === 'rejected' ? value : null;
  } catch {
    return null;
  }
}

function subscribe(callback: () => void) {
  listeners.add(callback);
  window.addEventListener('storage', callback);
  return () => {
    listeners.delete(callback);
    window.removeEventListener('storage', callback);
  };
}

function write(value: Exclude<CookieConsent, null>) {
  try {
    localStorage.setItem(STORAGE_KEY, value);
  } catch {
    // storage is unavailable: the banner will simply show again on the next visit
  }
  listeners.forEach((listener) => listener());
}

export function useCookieConsent() {
  const consent = useSyncExternalStore(subscribe, read, () => null);
  const accept = useCallback(() => write('accepted'), []);
  const reject = useCallback(() => write('rejected'), []);
  return { consent, accept, reject };
}
