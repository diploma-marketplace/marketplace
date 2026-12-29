import { useTranslation } from 'react-i18next';
import { Star } from '../StarRating';
import styles from './RatedName.module.css';

interface RatedNameProps {
  name: string;
  rating: number;
  reviewsCount: number;
}

/** Nickname with its rating next to it */
export function RatedName({ name, rating, reviewsCount }: RatedNameProps) {
  const { t } = useTranslation();

  return (
    <span className={styles.root}>
      <span className={styles.name}>{name}</span>
      {reviewsCount > 0 ? (
        <span className={styles.rating}>
          <Star className={styles.star} />
          <span className="visually-hidden">
            {t('reviews.ratingOutOf', { value: Number(rating.toFixed(1)) })},{' '}
            {t('reviews.count', { count: reviewsCount })}
          </span>
          <span aria-hidden="true">
            {rating.toFixed(1)} <span className={styles.count}>({reviewsCount})</span>
          </span>
        </span>
      ) : (
        <span className={styles.count}>{t('reviews.noRating')}</span>
      )}
    </span>
  );
}
