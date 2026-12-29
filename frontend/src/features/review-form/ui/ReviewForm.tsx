import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth, useAuthModal } from '@/features/auth';
import { Button, StarRatingInput, Textarea } from '@/shared/ui';
import {
  EMPTY_VALUES,
  LIMITS,
  toPayload,
  validateReview,
  type ReviewFieldErrors,
  type ReviewFormValues,
  type TextFieldName,
} from '../model/validation';
import { mapReviewError } from '../model/mapReviewError';
import { useCreateReview } from '../model/useCreateReview';
import styles from './ReviewForm.module.css';

interface ReviewFormProps {
  productId: number;
  sellerId: number;
  onCreated?: () => void;
}

const TEXT_FIELDS: TextFieldName[] = ['comment', 'pros', 'cons'];

export function ReviewForm({ productId, sellerId, onCreated }: ReviewFormProps) {
  const { t } = useTranslation();
  const { status, session } = useAuth();
  const { openLogin } = useAuthModal();
  const mutation = useCreateReview(productId);

  const [values, setValues] = useState<ReviewFormValues>(EMPTY_VALUES);
  const [errors, setErrors] = useState<ReviewFieldErrors>({});

  if (status === 'loading') return null;

  if (!session) {
    return (
      <div className={styles.box}>
        <p className={styles.note}>{t('reviews.loginToReview')}</p>
        <Button variant="primary" onClick={openLogin}>
          {t('header.login')}
        </Button>
      </div>
    );
  }

  // POST /api/reviews accepts the User role only and never the seller of the product
  if (session.role !== 'User' || session.userId === sellerId) {
    return (
      <div className={styles.box}>
        <p className={styles.note}>
          {t(
            session.userId === sellerId ? 'reviews.errors.ownProduct' : 'reviews.errors.forbidden',
          )}
        </p>
      </div>
    );
  }

  if (mutation.isSuccess) {
    return (
      <div className={styles.box}>
        <p className={styles.success} role="status">
          {t('reviews.thanks')}
        </p>
      </div>
    );
  }

  function change<K extends keyof ReviewFormValues>(field: K, value: ReviewFormValues[K]) {
    setValues((current) => ({ ...current, [field]: value }));
    setErrors((current) => ({ ...current, [field]: undefined }));
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (mutation.isPending) return;

    const nextErrors = validateReview(values);
    setErrors(nextErrors);
    mutation.reset();
    if (Object.keys(nextErrors).length > 0) return;

    mutation.mutate(toPayload(productId, values), { onSuccess: onCreated });
  }

  return (
    <form className={styles.box} onSubmit={handleSubmit} noValidate>
      <h2 className={styles.title}>{t('reviews.formTitle')}</h2>
      <p className={styles.note}>{t('reviews.buyersOnly')}</p>

      <StarRatingInput
        label={t('reviews.yourRating')}
        value={values.rating}
        onChange={(rating) => change('rating', rating)}
        error={errors.rating && t('reviews.errors.rating')}
        disabled={mutation.isPending}
      />

      {TEXT_FIELDS.map((field) => (
        <Textarea
          key={field}
          name={field}
          label={t(`reviews.fields.${field}`)}
          visibleLabel
          rows={field === 'comment' ? 4 : 2}
          value={values[field]}
          onChange={(event) => change(field, event.target.value)}
          error={errors[field] && t('reviews.errors.tooLong', { max: LIMITS[field] })}
          hint={`${values[field].trim().length} / ${LIMITS[field]}`}
          readOnly={mutation.isPending}
        />
      ))}

      {mutation.isError && (
        <p className={styles.error} role="alert">
          {t(`reviews.errors.${mapReviewError(mutation.error)}`)}
        </p>
      )}

      <Button variant="primary" type="submit" disabled={mutation.isPending}>
        {t(mutation.isPending ? 'reviews.submitting' : 'reviews.submit')}
      </Button>
    </form>
  );
}
