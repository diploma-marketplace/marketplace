import { useTranslation } from 'react-i18next';
import { Star } from './Star';
import styles from './StarRating.module.css';

interface StarRatingProps {
  /** 0..5, fractions are drawn as partially filled stars */
  value: number;
  size?: 'sm' | 'md' | 'lg';
}

const STARS = [0, 1, 2, 3, 4];

export function StarRating({ value, size = 'md' }: StarRatingProps) {
  const { t } = useTranslation();
  const clamped = Math.min(5, Math.max(0, value));

  return (
    <span
      className={`${styles.stars} ${styles[size]}`}
      role="img"
      aria-label={t('reviews.ratingOutOf', { value: Number(clamped.toFixed(1)) })}
    >
      {STARS.map((index) => (
        <span key={index} className={styles.slot}>
          <Star className={styles.empty} />
          <span
            className={styles.fill}
            style={{ width: `${Math.min(1, Math.max(0, clamped - index)) * 100}%` }}
          >
            <Star className={styles.filled} />
          </span>
        </span>
      ))}
    </span>
  );
}
