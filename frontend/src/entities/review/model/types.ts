export interface Review {
  id: number;
  authorName: string;
  authorAvatarUrl: string | null;
  rating: number;
  comment: string;
  pros: string | null;
  cons: string | null;
  isVerifiedPurchase: boolean;
  sellerReply: string | null;
  sellerRepliedAt: string | null;
  createdAt: string;
}

export interface ReviewsPage {
  items: Review[];
  page: number;
  totalPages: number;
  totalCount: number;
}

export interface NewReview {
  productId: number;
  rating: number;
  comment?: string;
  pros?: string;
  cons?: string;
}
