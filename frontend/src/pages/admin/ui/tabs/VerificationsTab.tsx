import { useCallback, useEffect, useState, type ChangeEvent } from 'react';
import {
  Badge,
  Button,
  ErrorState,
  Modal,
  Select,
  Table,
  TableFooter,
  Textarea,
  TextField,
  type TableColumn,
} from '@/shared/ui';
import { useDebouncedValue } from '@/shared/lib';
import {
  verificationsApi,
  type VerificationItem,
  type VerificationStatus,
  type VerificationType,
} from '@/entities/verification/api/verificationsApi';
import tabStyles from './Tabs.module.css';
import styles from './VerificationsTab.module.css';

const PAGE_SIZE = 5;

const TYPE_LABELS: Record<VerificationType, string> = {
  fop: 'FOP',
  company: 'Company',
};

const STATUS_LABELS: Record<VerificationStatus, string> = {
  pending: 'Pending',
  approved: 'Approved',
  rejected: 'Rejected',
};

function formatSubmittedDate(iso?: string | null): string {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return date.toLocaleDateString('en-US', {
    month: 'short',
    day: '2-digit',
    year: 'numeric',
  });
}

export function VerificationsTab() {
  const [items, setItems] = useState<VerificationItem[]>([]);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [isError, setIsError] = useState<boolean>(false);
  const [errorMessage, setErrorMessage] = useState<string>('Failed to load verifications.');
  const [actionError, setActionError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState<boolean>(false);
  const [pendingCount, setPendingCount] = useState(0);

  const [search, setSearch] = useState<string>('');
  const debouncedSearch = useDebouncedValue(search);
  const [typeFilter, setTypeFilter] = useState<VerificationType | 'all'>('all');
  const [statusFilter, setStatusFilter] = useState<VerificationStatus | 'all'>('pending');
  const [page, setPage] = useState<number>(1);

  const [selectedItem, setSelectedItem] = useState<VerificationItem | null>(null);
  const [reviewerComment, setReviewerComment] = useState<string>('');

  const fetchPage = useCallback(
    () =>
      verificationsApi.getVerifications({
        search: debouncedSearch,
        type: typeFilter,
        status: statusFilter,
        page,
        pageSize: PAGE_SIZE,
      }),
    [debouncedSearch, typeFilter, statusFilter, page]
  );

  useEffect(() => {
    let cancelled = false;

    const run = async () => {
      await Promise.resolve();
      if (cancelled) return;
      setIsLoading(true);
      setIsError(false);

      try {
        const response = await fetchPage();
        if (cancelled) return;
        setItems(response.items);
        setTotalCount(response.totalCount ?? response.items.length);
      } catch (e) {
        if (cancelled) return;
        setIsError(true);
        setErrorMessage(e instanceof Error ? e.message : 'Failed to load verifications.');
        setItems([]);
        setTotalCount(0);
      } finally {
        if (!cancelled) {
          setIsLoading(false);
        }
      }
    };

    void run();

    return () => {
      cancelled = true;
    };
  }, [fetchPage]);

  const handleRefresh = useCallback(async () => {
    setIsLoading(true);
    setIsError(false);

    try {
      const response = await fetchPage();
      if (response.items.length === 0 && page > 1) setPage(page - 1);
      setItems(response.items);
      setTotalCount(response.totalCount ?? response.items.length);
    } catch (e) {
      setIsError(true);
      setErrorMessage(e instanceof Error ? e.message : 'Failed to load verifications.');
      setItems([]);
      setTotalCount(0);
    } finally {
      setIsLoading(false);
    }
  }, [fetchPage, page]);

  useEffect(() => {
    let cancelled = false;
    verificationsApi
        .getVerificationsSummary()
        .then((summary) => {
          if (!cancelled) setPendingCount(summary.pending);
        })
        .catch(() => {});
    return () => {
      cancelled = true;
    };
  }, [items]);

  const openReviewModal = (item: VerificationItem) => {
    setActionError(null);
    setSelectedItem(item);
    setReviewerComment(item.reviewerComment ?? '');
  };

  const closeReviewModal = () => {
    if (submitting) return;
    setActionError(null);
    setSelectedItem(null);
    setReviewerComment('');
  };

  const handleDecision = async (decision: 'approved' | 'rejected') => {
    if (!selectedItem || submitting) return;
    setSubmitting(true);
    setActionError(null);

    try {
      const updated = await verificationsApi.reviewVerification({
        verificationId: selectedItem.id,
        decision,
        reviewerComment: reviewerComment.trim() || undefined,
      });

      setItems((prev) => {
        const next = prev.map((row) => (row.id === updated.id ? updated : row));
        if (statusFilter !== 'all' && updated.status !== statusFilter) {
          return next.filter((row) => row.id !== updated.id);
        }
        return next;
      });

      setSelectedItem(null);
      setReviewerComment('');
      void handleRefresh();
    } catch (e) {
      setActionError(e instanceof Error ? e.message : 'Failed to review verification.');
    } finally {
      setSubmitting(false);
    }
  };

  const columns: TableColumn<VerificationItem>[] = [
    { key: 'applicant', header: 'Applicant', cell: (row) => row.applicant },
    { key: 'type', header: 'Type', cell: (row) => TYPE_LABELS[row.type] },
    { key: 'taxCode', header: 'Tax code', cell: (row) => row.taxCode },
    { key: 'address', header: 'Address', cell: (row) => row.address },
    {
      key: 'submitted',
      header: 'Submitted',
      cell: (row) => formatSubmittedDate(row.submittedAt),
    },
    {
      key: 'status',
      header: 'Status',
      cell: (row) => (
        <span className={styles[`status_${row.status}`]}>
          <Badge>{STATUS_LABELS[row.status]}</Badge>
        </span>
      ),
    },
    {
      key: 'actions',
      header: 'Actions',
      cell: (row) => (
        <Button variant="ghost" onClick={() => openReviewModal(row)}>
          Review
        </Button>
      ),
    },
  ];

  return (
    <div className={tabStyles.page}>
      <div className={styles.header}>
        <div>
          <h2 className={tabStyles.title}>Verifications</h2>
          <p className={tabStyles.subtitle}>
            {pendingCount} applications waiting for a closer look.
          </p>
        </div>

        <Button
          variant="secondary"
          onClick={() => void handleRefresh()}
          disabled={isLoading}
        >
          Refresh
        </Button>
      </div>

      <div className={styles.filters}>
        <TextField
          label="Search"
          className={styles.searchField}
          placeholder="Search applicant or tax code"
          value={search}
          onChange={(e: ChangeEvent<HTMLInputElement>) => {
            setSearch(e.target.value);
            setPage(1);
          }}
        />

        <Select
          label="Type"
          value={typeFilter}
          onChange={(e: ChangeEvent<HTMLSelectElement>) => {
            setTypeFilter(e.target.value as VerificationType | 'all');
            setPage(1);
          }}
          options={[
            { value: 'all', label: 'Type: All' },
            { value: 'fop', label: 'FOP' },
            { value: 'company', label: 'Company' },
          ]}
        />

        <Select
          label="Status"
          value={statusFilter}
          onChange={(e: ChangeEvent<HTMLSelectElement>) => {
            setStatusFilter(e.target.value as VerificationStatus | 'all');
            setPage(1);
          }}
          options={[
            { value: 'pending', label: 'Status: Pending' },
            { value: 'all', label: 'Status: All' },
            { value: 'approved', label: 'Approved' },
            { value: 'rejected', label: 'Rejected' },
          ]}
        />
      </div>

      {isError && <ErrorState message={errorMessage} onRetry={() => void handleRefresh()} />}

      <div className={tabStyles.table}>
        <Table
          caption="Verifications"
          columns={columns}
          rows={items}
          getRowKey={(row) => row.id}
          isLoading={isLoading}
          footer={
            <TableFooter
              page={page}
              pageSize={PAGE_SIZE}
              totalCount={totalCount}
              onPageChange={setPage}
            />
          }
        />
      </div>

      <Modal
        open={Boolean(selectedItem)}
        onClose={closeReviewModal}
        title="Review verification"
        visibleTitle
        closable
        size="md"
        variant="form"
      >
        {selectedItem && (
          <div className={styles.modalBody}>
            <p className={styles.modalMeta}>
              Application #{selectedItem.applicationCode} · Submitted{' '}
              {formatSubmittedDate(selectedItem.submittedAt)}
            </p>

            <dl className={styles.summaryBox}>
              <div className={styles.summaryRow}>
                <dt>Applicant</dt>
                <dd>{selectedItem.applicant}</dd>
              </div>
              <div className={styles.summaryRow}>
                <dt>Business type</dt>
                <dd>{TYPE_LABELS[selectedItem.type]}</dd>
              </div>
              <div className={styles.summaryRow}>
                <dt>Tax code</dt>
                <dd>{selectedItem.taxCode}</dd>
              </div>
              <div className={styles.summaryRow}>
                <dt>Address</dt>
                <dd>{selectedItem.address}</dd>
              </div>
              <div className={styles.summaryRow}>
                <dt>Status</dt>
                <dd>{STATUS_LABELS[selectedItem.status]}</dd>
              </div>
            </dl>

            <Textarea
              id="reviewer-comment"
              label="Reviewer comment"
              placeholder="Add context for your decision..."
              value={reviewerComment}
              onChange={(e: ChangeEvent<HTMLTextAreaElement>) =>
                setReviewerComment(e.target.value)
              }
            />
            <p className={styles.commentHint}>
              Your comment will be included with the review decision.
            </p>

            {actionError && <ErrorState message={actionError} />}

            <div className={styles.modalFooter}>
              <Button
                variant="danger"
                disabled={submitting}
                onClick={() => void handleDecision('rejected')}
              >
                Reject
              </Button>
              <Button
                variant="primary"
                disabled={submitting}
                onClick={() => void handleDecision('approved')}
              >
                Approve
              </Button>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}