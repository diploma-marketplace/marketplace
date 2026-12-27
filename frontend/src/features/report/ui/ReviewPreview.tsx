import styles from './ReportPreview.module.css';

interface Props {
    avatar?: string;
    name: string;
    review: string;
    rating: number;
}

export function ReviewPreview({ avatar, name, rating, review}: Props) {
    return (
        <div className={styles.reviewPreview}>
            <div className={styles.reviewHeader}>
                {avatar ?
                    <img src={avatar} alt={name} className={styles.image}/>
                    :
                    <span className={styles.avatar} aria-hidden="true">{name.charAt(0)}</span>
                }
                <strong>{name}</strong>
                <span>{rating}</span>
            </div>
            <p>"{review}"</p>
        </div>
    );
}