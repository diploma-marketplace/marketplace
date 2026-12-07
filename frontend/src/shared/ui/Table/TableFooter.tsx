import { useTranslation } from 'react-i18next';
import { Pagination } from '../Pagination';
import styles from './Table.module.css';

interface TableFooterProps {
    page: number;
    pageSize: number;
    totalCount: number;
    onPageChange: (page: number) => void;
}

export function TableFooter({ page, pageSize, totalCount, onPageChange }: TableFooterProps) {
    const { t } = useTranslation();
    if (totalCount === 0) return null;

    const from = (page - 1) * pageSize + 1;
    const to = Math.min(page * pageSize, totalCount);
    const pageCount = Math.ceil(totalCount / pageSize);

    return (
        <div className={styles.footer}>
            <p className={styles.summary}>{t('admin.table.showing', { from, to, total: totalCount })}</p>
            <Pagination page={page} pageCount={pageCount} onChange={onPageChange} compact />
        </div>
    );
}
