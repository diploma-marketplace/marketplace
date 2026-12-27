import { useTranslation } from 'react-i18next';
import { Badge } from '@/shared/ui';
import type { OrderStatus } from '@/features/checkout';

export function StatusBadge({ status }: { status: OrderStatus }) {
  const { t } = useTranslation();
  const tone =
    status === 'Cancelled' || status === 'Returned'
      ? 'danger'
      : status === 'Created'
        ? 'warning'
        : 'neutral';

  return (
    <Badge tone={tone} size="sm">
      {t(`orders.status.${status}`)}
    </Badge>
  );
}
