import type { ReactNode } from 'react';
import { Skeleton } from '../Skeleton';
import styles from './Table.module.css';

export interface TableColumn<T> {
    key: string;
    header: ReactNode;
    cell: (row: T) => ReactNode;
    align?: 'start' | 'center' | 'end';
    width?: string;
}

interface TableProps<T> {
    caption: string;
    columns: TableColumn<T>[];
    rows: T[];
    getRowKey: (row: T) => string | number;
    isLoading?: boolean;
    skeletonRows?: number;
    empty?: ReactNode;
    footer?: ReactNode;
}

function alignClass(align: TableColumn<unknown>['align']) {
    if (align === 'center') return styles.center;
    if (align === 'end') return styles.end;
    return undefined;
}

export function Table<T>({caption, columns, rows, getRowKey, isLoading = false, skeletonRows = 5, empty, footer,}: TableProps<T>) {
    const showEmpty = !isLoading && rows.length === 0;

    return (
        <div className={styles.card}>
            <div className={styles.scroll}>
                <table className={styles.table} aria-busy={isLoading || undefined}>
                    <caption className="visually-hidden">{caption}</caption>
                    <thead>
                    <tr>
                        {columns.map((column) => (
                            <th
                                key={column.key}
                                scope="col"
                                style={{ width: column.width }}
                                className={alignClass(column.align)}
                            >
                                {column.header}
                            </th>
                        ))}
                    </tr>
                    </thead>
                    <tbody>
                    {isLoading &&
                        Array.from({ length: skeletonRows }, (_, index) => (
                            <tr key={`skeleton-${index}`}>
                                {columns.map((column) => (
                                    <td key={column.key}>
                                        <Skeleton height={20} />
                                    </td>
                                ))}
                            </tr>
                        ))}
                    {!isLoading &&
                        rows.map((row) => (
                            <tr key={getRowKey(row)}>
                                {columns.map((column) => (
                                    <td key={column.key} className={alignClass(column.align)}>
                                        {column.cell(row)}
                                    </td>
                                ))}
                            </tr>
                        ))}
                    {showEmpty && (
                        <tr>
                            <td colSpan={columns.length}>{empty}</td>
                        </tr>
                    )}
                    </tbody>
                </table>
            </div>
            {footer}
        </div>
    );
}
