import styles from './RecentList.module.css'
import {Badge, Button} from "@/shared/ui";

export interface RecentListItem{
    id: number;
    title: string;
    meta: string;
}

export interface RecentListProps {
    title: string;
    subTitle: string;
    count: number;
    items: RecentListItem[];
}

export function RecentList({ title, subTitle, count, items }: RecentListProps) {
    return(
        <section className={styles.list} aria-labeledby={title}>
            <header className={styles.listHeader}>
                <div className={styles.heading}>
                    <strong id="recent-list-title" className={styles.title}>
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
                            <Button variant="ghost" disabled>
                                Review
                            </Button>
                        </li>
                    ))}
                </ul>
            )}
        </section>
    )
}