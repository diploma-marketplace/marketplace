import { useTranslation } from 'react-i18next';
import { StarRating } from '@/shared/ui';
import type { Review } from '../model/types';
import styles from './ReviewCard.module.css';
import {ReportButton, ReviewPreview} from "@/features/report";

export function ReviewCard({ review }: { review: Review }) {
  const { t, i18n } = useTranslation();
  const date = new Intl.DateTimeFormat(i18n.language === 'en' ? 'en-GB' : 'uk-UA', {
    dateStyle: 'long',
  }).format(new Date(review.createdAt));

  return (
    <article className={styles.card}>
      <header className={styles.header}>
        {review.authorAvatarUrl ? (
          <img className={styles.avatar} src={review.authorAvatarUrl} alt="" />
        ) : (
          <span className={styles.avatar} aria-hidden="true">
            {review.authorName.charAt(0).toUpperCase()}
          </span>
        )}
        <div className={styles.who}>
          <h3 className={styles.author}>{review.authorName}</h3>
          <p className={styles.meta}>
            <time dateTime={review.createdAt}>{date}</time>
            {review.isVerifiedPurchase && <span> · {t('reviews.verified')}</span>}
          </p>
        </div>
        <StarRating value={review.rating} size="sm" />
      </header>

      {review.comment && <p className={styles.text}>{review.comment}</p>}
      {review.pros && (
        <p className={styles.text}>
          <strong>{t('reviews.pros')}:</strong> {review.pros}
        </p>
      )}
      {review.cons && (
        <p className={styles.text}>
          <strong>{t('reviews.cons')}:</strong> {review.cons}
        </p>
      )}

      {review.sellerReply && (
        <div className={styles.reply}>
          <p className={styles.replyTitle}>{t('reviews.sellerReply')}</p>
          <p className={styles.text}>{review.sellerReply}</p>
        </div>
      )}
      <div className={styles.footer}>
        <ReportButton
            type="Review"
            targetId={review.id}
            preview={
              <ReviewPreview
                  avatar={review.authorAvatarUrl ?? undefined}
                  name={review.authorName}
                  rating={review.rating}
                  review={review.comment}
              />
            }
        />
      </div>
    </article>
  );
}
