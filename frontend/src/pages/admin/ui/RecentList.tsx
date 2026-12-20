import styles from './RecentList.module.css';
import { Badge, Button } from '@/shared/ui';

export interface RecentListItem {
  id: number;
  title: string;
  meta: string;
}

export interface RecentListProps {
  title: string;
  subTitle: string;
  count: number;
  items: RecentListItem[];
  actionLabel?: string;
  onItemAction?: (id: number) => void;
  footerLabel?: string;
  onViewAll?: () => void;
}

export function RecentList({
                             title,
                             subTitle,
                             count,
                             items,
                             actionLabel = 'Review',
                             onItemAction,
                             footerLabel,
                             onViewAll,
                           }: RecentListProps) {
  const titleId = `recent-list-title-${title.toLowerCase().replace(/\s+/g, '-')}`;

  return (
    <section className={styles.list} aria-labelledby={titleId}>
      <header className={styles.listHeader}>
        <div className={styles.heading}>
          <strong id={titleId} className={styles.title}>
            {title}
          </strong>
          <p className={styles.subtitle}>{subTitle}</p>
        </div>
        <Badge>{count}</Badge>
      </header>

      {items.length === 0 ? (
        <p className={styles.empty}>Nothing to review right now.</p>
      ) : (
        <ul className={styles.list}>
          {items.map((item) => (
            <li key={item.id} className={styles.item}>
              <div>
                <p className={styles.itemTitle}>{item.title}</p>
                <p className={styles.itemMeta}>{item.meta}</p>
              </div>
              <Button
                variant="ghost"
                disabled={!onItemAction}
                onClick={() => onItemAction?.(item.id)}
              >
                {actionLabel}
              </Button>
            </li>
          ))}
        </ul>
      )}

      {footerLabel && onViewAll && (
        <Button variant="ghost" onClick={onViewAll}>
          {footerLabel}
        </Button>
      )}
    </section>
  );
}