import { useCallback, useEffect, useMemo, useState, type ChangeEvent } from "react";
import {
  Badge,
  Button,
  ErrorState,
  Modal,
  Select,
  Table,
  type TableColumn,
  TableFooter,
  Textarea,
  TextField,
} from "@/shared/ui";
import { useDebouncedValue } from "@/shared/lib";
import { reportsApi } from "@/entities/report/api/reportsApi";
import type {
  ReportItem,
  ReportReason,
  ReportStatus,
  ReportTargetType,
  ResolveReportPayload,
} from "@/entities/report/model/types";
import tabStyles from "./Tabs.module.css";
import styles from "./ReportsTab.module.css";

const PAGE_SIZE = 6;

const STATUS_LABELS: Record<ReportStatus, string> = {
  Pending: "Pending",
  InReview: "In review",
  Resolved: "Resolved",
  Dismissed: "Dismissed",
};

const TARGET_TYPE_LABELS: Record<ReportTargetType, string> = {
  product: "Product",
  review: "Review",
  user: "User",
  company: "Company / Sole proprietor",
};

const REASON_LABELS: Record<ReportReason, string> = {
  fraud: "Fraud",
  offensive_content: "Offensive content",
  prohibited_item: "Prohibited item",
  wrong_info: "Incorrect information",
  spam: "Spam / duplicate",
  other: "Other",
};

function formatDate(iso?: string | null): string {
  if (!iso) return "—";
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return d.toLocaleString("en-US", {
    day: "2-digit",
    month: "short",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

export function ReportsTab() {
  const [allReports, setAllReports] = useState<ReportItem[]>([]);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [isError, setIsError] = useState<boolean>(false);
  const [errorMessage, setErrorMessage] = useState<string>("Failed to load reports.");
  const [actionError, setActionError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState<boolean>(false);
  const [isMock, setIsMock] = useState<boolean>(true);

  const [search, setSearch] = useState<string>("");
  const debouncedSearch = useDebouncedValue(search);
  const [statusFilter, setStatusFilter] = useState<ReportStatus | "all">("all");
  const [targetTypeFilter, setTargetTypeFilter] = useState<ReportTargetType | "all">("all");
  const [reasonFilter, setReasonFilter] = useState<ReportReason | "all">("all");
  const [page, setPage] = useState<number>(1);

  const [selectedReport, setSelectedReport] = useState<ReportItem | null>(null);
  const [moderatorNote, setModeratorNote] = useState<string>("");
  const [targetAction, setTargetAction] =
      useState<ResolveReportPayload["action"]>("none");

  const fetchCurrentReports = useCallback(async () => {
    return reportsApi.getReports({
      search: debouncedSearch,
      status: statusFilter,
      targetType: targetTypeFilter,
      reason: reasonFilter,
    });
  }, [debouncedSearch, statusFilter, targetTypeFilter, reasonFilter]);

  useEffect(() => {
    let cancelled = false;

    Promise.resolve().then(() => {
      if (cancelled) return;
      setIsLoading(true);
      setIsError(false);
    });

    fetchCurrentReports()
        .then((res) => {
          if (cancelled) return;
          setAllReports(res.items);
          setIsMock(res.isMock);
        })
        .catch((e) => {
          if (cancelled) return;
          setIsError(true);
          setErrorMessage(e instanceof Error ? e.message : "Failed to load reports.");
        })
        .finally(() => {
          if (cancelled) return;
          setIsLoading(false);
        });

    return () => {
      cancelled = true;
    };
  }, [fetchCurrentReports]);

  const handleRefresh = async () => {
    setIsLoading(true);
    setIsError(false);
    try {
      const res = await fetchCurrentReports();
      setAllReports(res.items);
      setIsMock(res.isMock);
    } catch (e) {
      setIsError(true);
      setErrorMessage(e instanceof Error ? e.message : "Failed to load reports.");
    } finally {
      setIsLoading(false);
    }
  };

  const handleSearch = (value: string) => {
    setSearch(value);
    setPage(1);
  };

  const handleStatusChange = (value: string) => {
    setStatusFilter(value === "" ? "all" : (value as ReportStatus));
    setPage(1);
  };

  const handleTargetTypeChange = (value: string) => {
    setTargetTypeFilter(value === "" ? "all" : (value as ReportTargetType));
    setPage(1);
  };

  const handleReasonChange = (value: string) => {
    setReasonFilter(value === "" ? "all" : (value as ReportReason));
    setPage(1);
  };

  const handleReset = () => {
    setSearch("");
    setStatusFilter("all");
    setTargetTypeFilter("all");
    setReasonFilter("all");
    setPage(1);
  };

  const openDetails = (item: ReportItem) => {
    setActionError(null);
    setSelectedReport(item);
    setModeratorNote(item.moderatorNote);
    setTargetAction("none");
  };

  const handleDecision = async (
      status: ResolveReportPayload["status"]
  ) => {
    if (!selectedReport || submitting) return;
    setSubmitting(true);
    setIsError(false);
    setActionError(null);

    try {
      const res = await reportsApi.resolveReport({
        reportId: selectedReport.id,
        status,
        moderatorNote: moderatorNote.trim() || undefined,
        action: status === "Resolved" ? targetAction : "none",
      });

      setAllReports((prev) => prev.map((r) => (r.id === res.item.id ? res.item : r)));
      setSelectedReport(res.item);
      setIsMock(res.isMock);
    } catch (e) {
      setActionError(e instanceof Error ? e.message : "Failed to update report.");
    } finally {
      setSubmitting(false);
    }
  };

  const pagedRows = useMemo(() => {
    const start = (page - 1) * PAGE_SIZE;
    return allReports.slice(start, start + PAGE_SIZE);
  }, [allReports, page]);

  const columns: TableColumn<ReportItem>[] = [
    {
      key: "id",
      header: "ID",
      cell: (row) => <span>#{row.id}</span>,
    },
    {
      key: "status",
      header: "Status",
      cell: (row) => (
          <span className={styles[`status_${row.status}`]}>
          <Badge>{STATUS_LABELS[row.status]}</Badge>
        </span>
      ),
    },
    {
      key: "type",
      header: "Type",
      cell: (row) => TARGET_TYPE_LABELS[row.target.type],
    },
    {
      key: "target",
      header: "Target",
      cell: (row) => (
          <div className={styles.targetCell}>
            <div className={styles.targetTitle}>{row.target.title}</div>
            {row.description && (
                <div className={styles.targetDesc}>{row.description}</div>
            )}
          </div>
      ),
    },
    {
      key: "reason",
      header: "Reason",
      cell: (row) => REASON_LABELS[row.reason] ?? row.reason,
    },
    {
      key: "reporter",
      header: "Reporter",
      cell: (row) => (
          <div>
            <div>{row.reporter.fullName}</div>
            {row.reporter.statusType && (
                <div className={styles.mutedSmall}>{row.reporter.statusType}</div>
            )}
          </div>
      ),
    },
    {
      key: "createdAt",
      header: "Date",
      cell: (row) => <span className={styles.nowrap}>{formatDate(row.createdAt)}</span>,
    },
    {
      key: "actions",
      header: "Actions",
      cell: (row) => (
          <Button variant="ghost" onClick={() => openDetails(row)}>
            Review
          </Button>
      ),
    },
  ];

  return (
      <div className={tabStyles.page}>
        {isError && (
            <ErrorState message={errorMessage} onRetry={handleRefresh} />
        )}

        <div className={tabStyles.glance}>
          <div>
            <h2 className={tabStyles.title}>Reports</h2>
            <p className={tabStyles.subtitle}>
              Review user reports across {allReports.length} matching items ({isMock ? "MOCK" : "API"}).
            </p>
          </div>
          <div className={styles.headerActions}>
          <span className={isMock ? styles.sourceMock : styles.sourceApi}>
            <Badge>{isMock ? "MOCK" : "API"}</Badge>
          </span>
            <Button
                variant="primary"
                className={tabStyles.glanceBtn}
                onClick={handleRefresh}
                disabled={isLoading}
            >
              {isLoading ? "Loading..." : "Refresh"}
            </Button>
          </div>
        </div>

        <div className={tabStyles.sorting}>
          <div className={tabStyles.search}>
            <TextField
                label="Search reports"
                id="report-search"
                value={search}
                onChange={(e: ChangeEvent<HTMLInputElement>) => handleSearch(e.target.value)}
            />
          </div>
          <div className={tabStyles.sortOption}>
            <Select
                label="Status"
                id="report-status"
                placeholder="Status: All"
                value={statusFilter === "all" ? "" : statusFilter}
                onChange={(e: ChangeEvent<HTMLSelectElement>) => handleStatusChange(e.target.value)}
                options={[
                  { value: "Pending", label: "Pending" },
                  { value: "InReview", label: "In review" },
                  { value: "Resolved", label: "Resolved" },
                  { value: "Dismissed", label: "Dismissed" },
                ]}
            />
          </div>
          <div className={tabStyles.sortOption}>
            <Select
                label="Target type"
                id="report-target-type"
                placeholder="Target: All"
                value={targetTypeFilter === "all" ? "" : targetTypeFilter}
                onChange={(e: ChangeEvent<HTMLSelectElement>) => handleTargetTypeChange(e.target.value)}
                options={[
                  { value: "product", label: "Product" },
                  { value: "review", label: "Review" },
                  { value: "user", label: "User" },
                  { value: "company", label: "Company / Sole proprietor" },
                ]}
            />
          </div>
          <div className={tabStyles.sortOption}>
            <Select
                label="Reason"
                id="report-reason"
                placeholder="Reason: All"
                value={reasonFilter === "all" ? "" : reasonFilter}
                onChange={(e: ChangeEvent<HTMLSelectElement>) => handleReasonChange(e.target.value)}
                options={[
                  { value: "fraud", label: "Fraud" },
                  { value: "offensive_content", label: "Offensive content" },
                  { value: "prohibited_item", label: "Prohibited item" },
                  { value: "wrong_info", label: "Incorrect information" },
                  { value: "spam", label: "Spam / duplicate" },
                  { value: "other", label: "Other" },
                ]}
            />
          </div>
          <div className={tabStyles.resetBtn}>
            <Button variant="ghost" onClick={handleReset} className={tabStyles.sortingBtn}>
              Reset
            </Button>
          </div>
        </div>

        <div className={tabStyles.table}>
          <Table
              caption="Reports"
              columns={columns}
              rows={pagedRows}
              getRowKey={(row) => row.id}
              isLoading={isLoading}
              footer={
                <TableFooter
                    page={page}
                    pageSize={PAGE_SIZE}
                    totalCount={allReports.length}
                    onPageChange={setPage}
                />
              }
          />
        </div>

        <Modal
            open={selectedReport !== null}
            onClose={() => setSelectedReport(null)}
            title={selectedReport ? `Report #${selectedReport.id}` : "Report details"}
            size="md"
            visibleTitle
            closable
            variant="form"
        >
          {selectedReport && (
              <div className={styles.modalBody}>
                <div className={styles.detailBlock}>
                  <div className={styles.detailLabel}>Status</div>
                  <div>
                <span className={styles[`status_${selectedReport.status}`]}>
                  <Badge>{STATUS_LABELS[selectedReport.status]}</Badge>
                </span>
                  </div>
                </div>

                <div className={styles.detailBlock}>
                  <div className={styles.detailLabel}>Reported target</div>
                  <div className={styles.detailValue}>
                    {TARGET_TYPE_LABELS[selectedReport.target.type]} • ID #{selectedReport.target.id}
                  </div>
                  <div className={styles.detailTitle}>{selectedReport.target.title}</div>
                  {selectedReport.target.url && (
                      <a
                          href={selectedReport.target.url}
                          target="_blank"
                          rel="noreferrer"
                          className={styles.link}
                      >
                        View target →
                      </a>
                  )}
                </div>

                <div className={styles.detailBlock}>
                  <div className={styles.detailLabel}>Reason & description</div>
                  <div className={styles.detailValue}>{REASON_LABELS[selectedReport.reason] ?? selectedReport.reason}</div>
                  <p className={styles.detailText}>
                    {selectedReport.description || "No description provided"}
                  </p>
                </div>

                <div className={styles.detailBlock}>
                  <div className={styles.detailLabel}>Reporter</div>
                  <div className={styles.detailValue}>
                    {selectedReport.reporter.fullName} (ID #{selectedReport.reporter.id})
                  </div>
                  {selectedReport.reporter.email && (
                      <div className={styles.mutedSmall}>{selectedReport.reporter.email}</div>
                  )}
                  <div className={styles.mutedSmall}>
                    Created: {formatDate(selectedReport.createdAt)}
                  </div>
                </div>

                {/*<div className={styles.detailBlock}>
                  <Select
                      label="Target action when resolving"
                      id="report-target-action"
                      value={targetAction ?? "none"}
                      onChange={(e: ChangeEvent<HTMLSelectElement>) =>
                          setTargetAction(e.target.value as ResolveReportPayload["action"])
                      }
                      options={[
                        { value: "none", label: "Mark report as resolved only" },
                        { value: "hide_target", label: "Hide / remove reported target" },
                        { value: "block_user", label: "Block associated account" },
                      ]}
                  />
                </div>*/}

                <div className={styles.detailBlock}>
                  <Textarea
                      label="Moderator note"
                      id="report-moderator-note"
                      value={moderatorNote}
                      onChange={(e: ChangeEvent<HTMLTextAreaElement>) => setModeratorNote(e.target.value)}
                  />
                </div>

                {actionError && <ErrorState message={actionError} />}

                <div className={styles.modalFooter}>
                  <Button
                      variant="ghost"
                      disabled={submitting || moderatorNote.trim().length < 3}
                      onClick={() => handleDecision("InReview")}
                  >
                    Start review
                  </Button>
                  <Button
                      variant="ghost"
                      disabled={submitting || moderatorNote.trim().length < 3}
                      onClick={() => handleDecision("Dismissed")}
                  >
                    Dismiss
                  </Button>
                  <Button
                      variant="primary"
                      disabled={submitting || moderatorNote.trim().length < 3}
                      onClick={() => handleDecision("Resolved")}
                  >
                    Resolve
                  </Button>
                </div>
              </div>
          )}
        </Modal>
      </div>
  );
}