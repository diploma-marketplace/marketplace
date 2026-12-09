import styles from "./StatCard.module.css";

export interface StatCardProps {
    label: string;
    value: number;
    caption?: string;
}

export function StatCard({label, value, caption}: StatCardProps) {
    return (
        <div className={styles.stat}>
            <dt className={styles.label}>{label}</dt>
            <dd className={styles.count}>
                {value}
            </dd>
            <p className={styles.caption}>{caption}</p>
        </div>
    )
}