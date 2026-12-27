import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import styles from './Tabs.module.css';
import { Button, ErrorState, Skeleton } from '@/shared/ui';
import { StatCard } from '@/pages/admin/ui/StatCard.tsx';
import { RecentList } from '@/pages/admin/ui/RecentList.tsx';
import { useAdminAnalytics } from '@/features/admin-overview';
import { reportsApi, type ReportsSummary } from '@/entities/report/api/reportsApi';
import type { ReportItem, ReportReason, ReportStatus } from '@/entities/report/model/types';
import {
  verificationsApi,
  type VerificationItem,
  type VerificationStatus,
  type VerificationType,
  type VerificationsSummary,
} from '@/entities/verification/api/verificationsApi';

export type AdminTabKey = 'overview' | 'products' | 'categories' | 'users' | 'verifications' | 'reports';

interface OverviewTabProps {
  onSelectTab?: (tab: AdminTabKey, options?: { reviewId?: number }) => void;
}

const INITIAL_REPORTS_SUMMARY: ReportsSummary = {
  total: 0,
  pending: 0,
  inReview: 0,
  resolved: 0,
  dismissed: 0,
  isMock: true,
};

const INITIAL_VERIFICATIONS_SUMMARY: VerificationsSummary = {
  total: 0,
  pending: 0,
  approved: 0,
  rejected: 0,
  isMock: true,
};

const REPORT_STATUS_LABELS: Record<ReportStatus, string> = {
  Pending: 'Pending',
  InReview: 'In review',
  Resolved: 'Resolved',
  Dismissed: 'Dismissed',
};

const REPORT_REASON_LABELS: Record<ReportReason, string> = {
  fraud: 'Fraud',
  offensive_content: 'Offensive content',
  prohibited_item: 'Prohibited item',
  wrong_info: 'Incorrect information',
  spam: 'Spam / duplicate',
  other: 'Other',
};

const VERIFICATION_TYPE_LABELS: Record<VerificationType, string> = {
  fop: 'FOP',
  company: 'Company',
};

const VERIFICATION_STATUS_LABELS: Record<VerificationStatus, string> = {
  pending: 'Pending',
  approved: 'Approved',
  rejected: 'Rejected',
};

function formatRelativeOrDate(iso?: string | null): string {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return date.toLocaleDateString('en-US', {
    month: 'short',
    day: '2-digit',
  });
}

export function OverviewTab({ onSelectTab }: OverviewTabProps) {
  const navigate = useNavigate();
  const { isPending, data, isError, isFetching, refetch } = useAdminAnalytics();

  const [reportsSummary, setReportsSummary] = useState<ReportsSummary>(INITIAL_REPORTS_SUMMARY);
  const [recentReports, setRecentReports] = useState<ReportItem[]>([]);
  const [listsFailed, setListsFailed] = useState(false);

  const [verificationsSummary, setVerificationsSummary] = useState<VerificationsSummary>(
      INITIAL_VERIFICATIONS_SUMMARY
  );
  const [recentVerifications, setRecentVerifications] = useState<VerificationItem[]>([]);

  const isLoading = isPending || (isError && isFetching);
  const showError = isError && !isFetching;

  const goToAdminTab = useCallback(
      (tab: AdminTabKey, reviewId?: number) => {
        if (onSelectTab) {
          onSelectTab(tab, reviewId !== undefined ? { reviewId } : undefined);
          return;
        }

        const params = new URLSearchParams({ tab });
        if (reviewId !== undefined) {
          params.set('reviewId', String(reviewId));
        }
        navigate({ search: `?${params.toString()}` });
      },
      [navigate, onSelectTab]
  );

  useEffect(() => {
    let cancelled = false;

    Promise.allSettled([
      reportsApi.getReportsSummary(),
      reportsApi.getReports({ status: 'Pending' }),
      verificationsApi.getVerificationsSummary(),
      verificationsApi.getVerifications({ status: 'pending' }),
    ]).then((results) => {
        if (cancelled) return;
        const [repSummary, pendingReports, verSummary, pendingVerifications] = results;

        if (repSummary.status === 'fulfilled') setReportsSummary(repSummary.value);
        if (pendingReports.status === 'fulfilled') setRecentReports(pendingReports.value.items.slice(0, 5));
        if (verSummary.status === 'fulfilled') setVerificationsSummary(verSummary.value);
        if (pendingVerifications.status === 'fulfilled') setRecentVerifications(pendingVerifications.value.items.slice(0, 5));

        setListsFailed(results.some((r) => r.status === 'rejected'));
    });

    return () => {
      cancelled = true;
    };
  }, []);

  const recentReportItems = useMemo(
      () =>
          recentReports.map((report) => ({
            id: report.id,
            title: report.target.title,
            meta: `${REPORT_REASON_LABELS[report.reason] ?? report.reason} • ${REPORT_STATUS_LABELS[report.status]}`,
          })),
      [recentReports]
  );

  const recentVerificationItems = useMemo(
      () =>
          recentVerifications.map((item) => ({
            id: item.id,
            title: item.applicant,
            meta: `${VERIFICATION_TYPE_LABELS[item.type]} • Submitted ${formatRelativeOrDate(item.submittedAt)} • ${VERIFICATION_STATUS_LABELS[item.status]}`,
          })),
      [recentVerifications]
  );

  const pendingReportsCount =
      reportsSummary.total > 0 ? reportsSummary.pending : (data?.pendingReportsCount ?? 0);

  const pendingVerificationsCount =
      verificationsSummary.total > 0
          ? verificationsSummary.pending
          : (data?.pendingVerificationsCount ?? 0);

  return (
      <div className={styles.page}>
        <div className={styles.glance}>
          <div>
            <h2 className={styles.title}>Marketplace at a glance</h2>
            <p className={styles.subtitle}>A clear view of today&apos;s activity</p>
          </div>
          <div>
            <Button
                variant="primary"
                className={styles.glanceBtn}
                onClick={() => navigate('/catalog')}
            >
              View products
            </Button>
          </div>
        </div>

        {isLoading && (
            <div className={styles.grid} aria-busy="true">
              {Array.from({ length: 6 }, (_, index) => (
                  <Skeleton key={index} height={120} />
              ))}
            </div>
        )}

        {showError && <ErrorState message="Failed to load data." onRetry={() => refetch()} />}

        {data && (
            <div className={styles.grid}>
              <StatCard
                  label="Users"
                  value={data.totalUsersCount}
                  caption="-- this month (placeholder)"
              />
              <StatCard
                  label="Active Products"
                  value={data.totalActiveProductsCount}
                  caption="-- this month (placeholder)"
              />
              <StatCard
                  label="Orders"
                  value={data.totalOrdersCount}
                  caption="-- this month (placeholder)"
              />
              <StatCard
                  label="GMV"
                  value={data.grossMerchandiseVolumeUah}
                  caption="-- this month (placeholder)"
              />
              <StatCard
                  label="Commission"
                  value={data.platformCommissionRevenueUah}
                  caption="-- this month (placeholder)"
              />
              <StatCard
                  label="Pending for review"
                  value={pendingVerificationsCount + pendingReportsCount}
                  caption={`${pendingVerificationsCount} verifications - ${pendingReportsCount} reports`}
              />
            </div>
        )}
          {listsFailed && <ErrorState message="Some reports or verifications couldn't be loaded." />}

        <div className={styles.lists}>
          <RecentList
              title="New verifications"
              subTitle="Help trusted businesses get started."
              count={verificationsSummary.pending}
              items={recentVerificationItems}
              actionLabel="Review"
              onItemAction={(id) => goToAdminTab('verifications', id)}
              footerLabel="View all verifications"
              onViewAll={() => goToAdminTab('verifications')}
          />
          <RecentList
              title="New reports"
              subTitle="Keep Future Market safe and reliable."
              count={reportsSummary.pending + reportsSummary.inReview}
              items={recentReportItems}
              actionLabel="Review"
              onItemAction={(id) => goToAdminTab('reports', id)}
              footerLabel="View all reports"
              onViewAll={() => goToAdminTab('reports')}
          />
        </div>

        <div className={styles.quote}>
          <strong className={styles.quoteMain}>A little care goes a long way.</strong>
          <p className={styles.subquote}>
            Review pending submissions to keep the marketplace moving.
          </p>
          <p className={styles.updatedAt}>No updatedAt yet.</p>
        </div>
      </div>
  );
}