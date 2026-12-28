import styles from './ReportPreview.module.css';
import type {SellerType} from "@/entities/product";
import {Badge} from "@/shared/ui";
import {formatPrice} from "@/shared/lib";

interface Props {
    imageUrl?: string;
    title: string;
    price: number;
    sellerType: SellerType;
}

export function ProductPreview({ imageUrl, title, price, sellerType }: Props) {
    const SELLER_LABELS: Record<SellerType, string> = {
        marketplace: "Marketplace",
        company: "Company",
        fop: "FOP"
    }

    return (
        <div className={styles.preview}>
            <img className={styles.image} src={imageUrl} alt={title} />
            <div>
                <strong>{title}</strong>
                <p>{formatPrice(price)}</p>
            </div>
            <Badge variant="reportTag">{SELLER_LABELS[sellerType]}</Badge>
        </div>
    );
}