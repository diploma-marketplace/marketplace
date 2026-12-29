
import { useEffect, useId, useRef, type ReactNode } from 'react';
import styles from './Modal.module.css';

interface ModalProps {
  open: boolean;
  onClose: () => void;
  title: string;
  children: ReactNode;
  size?: 'default' | 'wide' | 'sm' | 'md' | 'lg';
  variant?: 'default' | 'form' | 'reportForm';
  visibleTitle?: boolean;
  closable?: boolean;
  closeLabel?: string;
}

function CloseIcon() {
  return (
    <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true">
      <path
        d="M6 6l12 12M18 6L6 18"
        stroke="currentColor"
        strokeWidth="1.5"
        strokeLinecap="round"
        fill="none"
      />
    </svg>
  );
}

export function Modal({
  open,
  onClose,
  title,
  children,
  size = 'default',
  variant = 'default',
  visibleTitle = false,
  closable = false,
  closeLabel = 'Close',
}: ModalProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const pressStartedOnBackdrop = useRef(false);
  const titleId = useId();

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;

    if (open && !dialog.open) dialog.showModal();
    if (!open && dialog.open) dialog.close();
  }, [open]);

  useEffect(() => {
    if (!open) return;

    const previous = document.body.style.overflow;
    document.body.style.overflow = 'hidden';

    return () => {
      document.body.style.overflow = previous;
    };
  }, [open]);

  const contentClassName = [
    styles.content,
    size === 'wide' ? styles.contentWide : '',
    size === 'md' ? styles.md : '',
    size === 'lg' ? styles.lg : '',
    size === 'sm' ? styles.sm : '',
    variant === 'form' ? styles.form : '',
    variant === 'reportForm' ? styles.reportForm : '',
  ]
    .filter(Boolean)
    .join(' ');

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={titleId}
      className={styles.dialog}
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
      onMouseDown={(event) => {
        pressStartedOnBackdrop.current = event.target === event.currentTarget;
      }}
      onClick={(event) => {
        if (
          pressStartedOnBackdrop.current &&
          event.target === event.currentTarget
        ) {
          onClose();
        }
        pressStartedOnBackdrop.current = false;
      }}
    >
      <div className={contentClassName}>
        {closable && (
          <button
            type="button"
            className={styles.close}
            aria-label={closeLabel}
            onClick={onClose}
          >
            {variant === 'form' ? <CloseIcon /> : '×'}
          </button>
        )}

        <h2
          id={titleId}
          className={visibleTitle ? styles.title : 'visually-hidden'}
        >
          {title}
        </h2>

        {children}
      </div>
    </dialog>
  );
}
