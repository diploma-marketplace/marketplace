import { Button } from '../Button';
import styles from './EmptyState.module.css';
import { type StateAction, useRunAction } from '@/shared/ui/state-action.ts';

interface EmptyStateProps {
  title: string;
  description?: string;
  action?: StateAction;
}

export function EmptyState({ title, action, description }: EmptyStateProps) {
  const run = useRunAction();

  return (
    <div className={styles.root}>
      <h2 className={styles.title}>{title}</h2>
      {description && <p className={styles.description}>{description}</p>}
      {action && (
        <Button variant="primary" onClick={() => run(action)}>
          {action.label}
        </Button>
      )}
    </div>
  );
}
