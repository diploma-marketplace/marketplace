import type { NewReview } from '@/entities/review';

// same limits as CreateReviewRequest on the backend
export const LIMITS = { comment: 3000, pros: 500, cons: 500 } as const;

export type TextFieldName = keyof typeof LIMITS;

export interface ReviewFormValues {
  rating: number;
  comment: string;
  pros: string;
  cons: string;
}

export const EMPTY_VALUES: ReviewFormValues = { rating: 0, comment: '', pros: '', cons: '' };

export type ReviewFieldErrors = Partial<Record<keyof ReviewFormValues, 'rating' | 'tooLong'>>;

export function validateReview(values: ReviewFormValues): ReviewFieldErrors {
  const errors: ReviewFieldErrors = {};
  if (!Number.isInteger(values.rating) || values.rating < 1 || values.rating > 5) {
    errors.rating = 'rating';
  }
  (Object.keys(LIMITS) as TextFieldName[]).forEach((field) => {
    if (values[field].trim().length > LIMITS[field]) errors[field] = 'tooLong';
  });
  return errors;
}

export function toPayload(productId: number, values: ReviewFormValues): NewReview {
  return {
    productId,
    rating: values.rating,
    comment: values.comment.trim() || undefined,
    pros: values.pros.trim() || undefined,
    cons: values.cons.trim() || undefined,
  };
}
