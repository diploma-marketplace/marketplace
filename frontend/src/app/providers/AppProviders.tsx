import type { ReactNode } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthModalProvider, AuthProvider } from '@/features/auth';
import { PreferencesProvider } from './preferences/PreferencesProvider';
import { CartModalProvider } from '@/features/cart-modal';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      refetchOnWindowFocus: false,
      retry: 1,
    },
  },
});

export function AppProviders({ children }: { children: ReactNode }) {
  return (
    <QueryClientProvider client={queryClient}>
      <PreferencesProvider>
        <AuthProvider>
          <AuthModalProvider>
            <CartModalProvider>{children}</CartModalProvider>
          </AuthModalProvider>
        </AuthProvider>
      </PreferencesProvider>
    </QueryClientProvider>
  );
}
