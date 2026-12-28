import styles from './ReportPreview.module.css';
import {Badge} from "@/shared/ui";

interface Props {
    avatar?: string;
    name: string;
    rating: number;
    reviewsCount: number;
    typeLabel: string;
}

export function SellerPreview({ avatar, name, rating, reviewsCount, typeLabel }: Props) {
    return (
        <div className={styles.preview}>
            {avatar ?
                <img src={avatar} alt={name} className={styles.image}/>
                :
                <span className={styles.avatar} aria-hidden="true">{name.charAt(0)}</span>
            }
            <div>
                <strong>{name}</strong>
                <p>★ {rating} ({reviewsCount} reviews)</p>
            </div>
            <Badge variant="reportTag">{typeLabel}</Badge>
        </div>
    );
}