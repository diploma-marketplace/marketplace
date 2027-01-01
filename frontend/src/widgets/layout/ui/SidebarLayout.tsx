import { Outlet } from 'react-router-dom';
import { Sidebar } from '@/widgets/sidebar';
import { WishlistSidebar } from '@/widgets/wishlist/ui/WishlistSidebar';
import styles from './SidebarLayout.module.css';

export function SidebarLayout() {
  return (
    <div className={styles.body}>
      <Sidebar />
      
      <main className={styles.main}>
        <Outlet />
      </main>

      <WishlistSidebar />
    </div>
  );
}