export type VerificationType = 'fop' | 'company';

export type VerificationStatus = 'pending' | 'approved' | 'rejected';

export interface VerificationItem {
  id: number;
  applicationCode: string;
  applicant: string;
  type: VerificationType;
  taxCode: string;
  address: string;
  submittedAt: string;
  status: VerificationStatus;
  reviewerComment?: string | null;
  reviewedAt?: string | null;
}

export interface VerificationsFilter {
  search?: string;
  type?: VerificationType | 'all';
  status?: VerificationStatus | 'all';
  page?: number;
  pageSize?: number;
}

export interface VerificationsResponse {
  items: VerificationItem[];
  totalCount?: number;
}

export interface ReviewVerificationPayload {
  verificationId: number;
  decision: Extract<VerificationStatus, 'approved' | 'rejected'>;
  reviewerComment?: string;
}