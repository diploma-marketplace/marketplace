export type ReportStatus = 'pending' | 'in_review' | 'resolved' | 'dismissed';

export type ReportTargetType = 'product' | 'review' | 'user' | 'company';

export type ReportReason =
  | 'spam'
  | 'fraud'
  | 'prohibited_item'
  | 'offensive_content'
  | 'wrong_info'
  | 'other';

export interface ReportUserRef {
  id: number;
  fullName: string;
  email?: string;
  statusType?: string | null; // например: "ФОП", "Компанія" или null
}

export interface ReportTargetRef {
  id: number;
  type: ReportTargetType;
  title: string; // название товара, фрагмент отзыва или имя пользователя/компании
  url?: string; // опциональная ссылка на объект
}

export interface ReportItem {
  id: number;
  status: ReportStatus;
  reason: ReportReason;
  description?: string | null;
  createdAt: string; // ISO string
  updatedAt?: string | null;
  reporter: ReportUserRef;
  target: ReportTargetRef;
  moderatorNote?: string | null;
}

export interface ReportsFilter {
  search?: string;
  status?: ReportStatus | 'all';
  targetType?: ReportTargetType | 'all';
  reason?: ReportReason | 'all';
}

export interface ResolveReportPayload {
  reportId: number;
  status: Extract<ReportStatus, 'resolved' | 'dismissed' | 'in_review'>;
  moderatorNote?: string;
  // Опциональное действие над объектом жалобы (если бэкенд поддерживает)
  action?: 'none' | 'hide_target' | 'block_user';
}