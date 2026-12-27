import { ApiError } from '@/shared/api';
import type { NewReview, Review, ReviewsPage } from '../model/types';

const SEED: Pick<Review, 'authorName' | 'rating' | 'comment' | 'pros' | 'cons' | 'sellerReply'>[] =
  [
    {
      authorName: 'Олена К.',
      rating: 5,
      comment: 'Товар відповідає опису, доставили швидко. Користуюся вже тиждень, усе добре.',
      pros: 'Якість, пакування',
      cons: null,
      sellerReply: 'Дякуємо за відгук!',
    },
    {
      authorName: 'Андрій',
      rating: 4,
      comment: 'Загалом задоволений, але інструкція могла б бути детальнішою.',
      pros: 'Ціна',
      cons: 'Коротка інструкція',
      sellerReply: null,
    },
    { authorName: 'Марія П.', rating: 4, comment: '', pros: null, cons: null, sellerReply: null },
  ];

const added = new Map<number, Review[]>();

function seedReviews(productId: number): Review[] {
  return Array.from({ length: 12 }, (_, i) => {
    const seed = SEED[i % SEED.length];
    const createdAt = new Date(Date.UTC(2026, 11, 20 - i)).toISOString();
    return {
      ...seed,
      id: productId * 1000 + i,
      authorAvatarUrl: null,
      isVerifiedPurchase: true,
      sellerRepliedAt: seed.sellerReply ? createdAt : null,
      createdAt,
    };
  });
}

const delay = (ms: number) => new Promise((resolve) => window.setTimeout(resolve, ms));

export async function mockFetchProductReviews(
  productId: number,
  page: number,
  pageSize: number,
): Promise<ReviewsPage> {
  await delay(250);
  const all = [...(added.get(productId) ?? []), ...seedReviews(productId)];
  return {
    items: all.slice((page - 1) * pageSize, page * pageSize),
    page,
    totalPages: Math.ceil(all.length / pageSize),
    totalCount: all.length,
  };
}

export async function mockCreateReview(input: NewReview): Promise<Review> {
  await delay(400);
  if (added.has(input.productId)) {
    throw new ApiError(409, 'REVIEW_ALREADY_EXISTS', 'You have already reviewed this product.');
  }
  const review: Review = {
    id: Date.now(),
    authorName: 'Ви',
    authorAvatarUrl: null,
    rating: input.rating,
    comment: input.comment ?? '',
    pros: input.pros ?? null,
    cons: input.cons ?? null,
    isVerifiedPurchase: true,
    sellerReply: null,
    sellerRepliedAt: null,
    createdAt: new Date().toISOString(),
  };
  added.set(input.productId, [review]);
  return review;
}
