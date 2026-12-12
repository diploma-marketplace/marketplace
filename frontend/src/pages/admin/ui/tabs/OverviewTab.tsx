import { useEffect, useMemo, useState } from "react";
import styles from "./Tabs.module.css";
import { Button, ErrorState, Skeleton } from "@/shared/ui";
import { useNavigate } from "react-router-dom";
import { StatCard } from "@/pages/admin/ui/StatCard.tsx";
import { useAdminAnalytics } from "@/features/admin-overview";
import { RecentList } from "@/pages/admin/ui/RecentList.tsx";
import { reportsApi, type ReportsSummary } from "@/entities/report/api/reportsApi";
import type { ReportItem, ReportReason, ReportStatus } from "@/entities/report/model/types";

const INITIAL_SUMMARY: ReportsSummary = {
  total: 0,
  pending: 0,
  inReview: 0,
  resolved: 0,
  dismissed: 0,
  isMock: true,
};

const STATUS_LABELS: Record<ReportStatus, string> = {
  pending: "Pending",
  in_review: "In review",
  resolved: "Resolved",
  dismissed: "Dismissed",
};

const REASON_LABELS: Record<ReportReason, string> = {
  fraud: "Fraud",
  offensive_content: "Offensive content",
  prohibited_item: "Prohibited item",
  wrong_info: "Incorrect information",
  spam: "Spam / duplicate",
  other: "Other",
};

export function OverviewTab() {
  const navigate = useNavigate();
  const { isPending, data, isError, isFetching, refetch } = useAdminAnalytics();

  const [reportsSummary, setReportsSummary] = useState<ReportsSummary>(INITIAL_SUMMARY);
  const [recentReports, setRecentReports] = useState<ReportItem[]>([]);

  const isLoading = isPending || (isError && isFetching);
  const showError = isError && !isFetching;

  useEffect(() => {
    let cancelled = false;

    Promise.all([
      reportsApi.getReportsSummary(),
      reportsApi.getReports({ status: "pending" }),
    ])
      .then(([summary, pendingRes]) => {
        if (cancelled) return;
        setReportsSummary(summary);
        setRecentReports(pendingRes.items.slice(0, 5));
      })
      .catch(() => {
        if (cancelled) return;
        setReportsSummary(INITIAL_SUMMARY);
        setRecentReports([]);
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
        meta: `${REASON_LABELS[report.reason]} • ${STATUS_LABELS[report.status]}`,
      })),
    [recentReports]
  );

  const pendingReportsCount =
    reportsSummary.total > 0 ? reportsSummary.pending : (data?.pendingReportsCount ?? 0);

  const pendingVerificationsCount = data?.pendingVerificationsCount ?? 0;

  return (
    <div className={styles.page}>
      <div className={styles.glance}>
        <div>
          <h2 className={styles.title}>Marketplace at a glance</h2>
          <p className={styles.subtitle}>A clear view of today's activity</p>
        </div>
        <div>
          <Button
            variant="primary"
            className={styles.glanceBtn}
            onClick={() => navigate("/catalog")}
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

      {showError && (
        <ErrorState message="Failed to load data." onRetry={() => refetch()} />
      )}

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

      <div className={styles.lists}>
        <RecentList
          title="New verifications"
          subTitle="Help trusted businesses get started."
          count={0}
          items={[]}
        />
        <RecentList
          title="New reports"
          subTitle="Keep Future Market safe and reliable."
          count={reportsSummary.pending + reportsSummary.inReview}
          items={recentReportItems}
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