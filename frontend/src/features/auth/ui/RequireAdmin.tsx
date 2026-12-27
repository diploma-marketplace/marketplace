import type { ReactNode } from 'react';
import { Outlet } from 'react-router-dom';
import { Skeleton } from '@/shared/ui';
import { useAuth } from '../model/useAuth';
import styles from './RequireAdmin.module.css';

interface RequireAdminProps {
    fallback: ReactNode;
    children?: ReactNode;
}

export function RequireAdmin({ fallback, children }: RequireAdminProps) {
    const { status, session } = useAuth();

    if (status === 'loading') {
        return (
            <div className={styles.loading} aria-busy="true">
                <Skeleton height={40} width={260} />
                <Skeleton height={48} />
                <Skeleton height={320} />
            </div>
        );
    }

    if (status !== 'authenticated' || session?.role !== 'Admin') return <>{fallback}</>;
    return <>{children ?? <Outlet />}</>;
}
