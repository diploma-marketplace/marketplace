import { ApiError } from '@/shared/api';

const BY_CODE: Record<string, string> = {
  PURCHASE_REQUIRED: 'purchaseRequired',
  REVIEW_ALREADY_EXISTS: 'alreadyExists',
  SELF_REVIEW_FORBIDDEN: 'ownProduct',
  NETWORK_ERROR: 'network',
};

/** Returns a key inside "reviews.errors" */
export function mapReviewError(error: unknown): string {
  if (!(error instanceof ApiError)) return 'unknown';
  if (BY_CODE[error.code]) return BY_CODE[error.code];
  if (error.status === 401) return 'sessionExpired';
  if (error.status === 403) return 'forbidden';
  if (error.status === 400) return 'invalid';
  if (error.status === 429) return 'tooMany';
  return 'unknown';
}
