import { createBrowserRouter } from 'react-router-dom';
import { MainLayout, SidebarLayout } from '@/widgets/layout';
import { HomePage } from '@/pages/home';
import { ProfilePage } from '@/pages/profile';
import { CatalogPage } from '@/pages/catalog';
import { ProductPage } from '@/pages/product';
import { TermsPage, PrivacyPage, CookiesPage, ProhibitedItemsPage } from '@/pages/legal';
import { ErrorPage, NotFoundPage } from '@/pages/errors';
import {ADMIN_PATH} from "@/shared/config/routes.ts";
import {RequireAdmin} from "@/features/auth";


export const router = createBrowserRouter([
  {
    path: '/',
    element: <MainLayout/>,
    errorElement: <ErrorPage/>, // last resort, no header/footer
    children: [
      {
        errorElement: <ErrorPage/>, //used for every page below, header and footer stay
        children: [
          {
            element: <SidebarLayout/>,
            children: [
              {index: true, element: <HomePage/>},
              {path: 'catalog', element: <CatalogPage/>},
            ],
          },
          {path: 'profile', element: <ProfilePage/>},
          { path: 'product/:id', element: <ProductPage /> },
          {path: 'terms', element: <TermsPage/>},
          {path: 'privacy', element: <PrivacyPage/>},
          {path: 'cookies', element: <CookiesPage/>},
          {path: 'prohibited-items', element: <ProhibitedItemsPage/>},
          {path: '*', element: <NotFoundPage/>},
          { path: 'profile', element: <ProfilePage /> },
          { path: 'terms', element: <TermsPage /> },
          { path: 'privacy', element: <PrivacyPage /> },
          { path: 'cookies', element: <CookiesPage /> },
          { path: 'prohibited-items', element: <ProhibitedItemsPage /> },
          {
            element: <RequireAdmin fallback={<NotFoundPage />} />,
            children: [
              {
                path: ADMIN_PATH,
                lazy: async () => {
                  const { AdminPage } = await import('@/pages/admin');
                  return { Component: AdminPage };
                },
              },
            ],
          },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
]);
