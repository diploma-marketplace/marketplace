import { useTranslation } from 'react-i18next';
import styles from './ErrorState.module.css';
import { Button } from '../Button';

type ErrorStateProps = {
  message: string;
  description?: string;
  onRetry?: () => void;
  isRetrying?: boolean;
};

export function ErrorState({ message, description, onRetry, isRetrying }: ErrorStateProps) {
  const { t } = useTranslation();

  return (
    <div role="alert" className={styles.root}>
      <p className={styles.message}>{message}</p>
      {description && <p className={styles.description}>{description}</p>}
      {onRetry && (
        <Button variant="primary" onClick={onRetry} disabled={isRetrying}>
          {t('common.tryAgain')}
        </Button>
      )}
    </div>
  );
}
