import styles from './ReportPreview.module.css';
import {StarRating} from "@/shared/ui";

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
                <span className={styles.stars}>
                    <StarRating value={rating} size="sm" />
                </span>
            </div>
            <p className={styles.reviewText}>"{review}"</p>
        </div>
    );
}