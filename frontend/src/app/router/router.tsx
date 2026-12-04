import { createBrowserRouter } from 'react-router-dom';
import { MainLayout, SidebarLayout } from '@/widgets/layout';
import { HomePage } from '@/pages/home';
import { ProfilePage } from '@/pages/profile';
import { CatalogPage } from '@/pages/catalog';
import { TermsPage, PrivacyPage, CookiesPage, ProhibitedItemsPage } from '@/pages/legal';
import {NotFoundPage} from "@/pages/errors";


export const router = createBrowserRouter([
  {
    path: '/',
    element: <MainLayout />,
    children: [
      {
        element: <SidebarLayout />,
        children: [
          { index: true, element: <HomePage /> },
          { path: 'catalog', element: <CatalogPage /> },
        ],
      },
      { path: 'profile', element: <ProfilePage /> },
      { path: 'terms', element: <TermsPage /> },
      { path: 'privacy', element: <PrivacyPage /> },
      { path: 'cookies', element: <CookiesPage /> },
      { path: 'prohibited-items', element: <ProhibitedItemsPage /> },
      {path: '*', element: <NotFoundPage /> },
    ],
  },
]);
