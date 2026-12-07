import { useEffect, useId, useRef, type ReactNode } from 'react';
import styles from './Modal.module.css';

interface ModalProps {
  open: boolean;
  onClose: () => void;
  title: string;
  children: ReactNode;
  size?: 'sm' | 'md';
  visibleTitle?: boolean;
  closable?: boolean;
  closeLabel?: string;
}

export function Modal({ open, onClose, title, children, size = "sm", visibleTitle = false, closable = false, closeLabel = 'Close' }: ModalProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const pressStartedOnBackdrop = useRef<boolean>(false);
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
            if (pressStartedOnBackdrop.current && event.target === event.currentTarget) onClose();
          }}
      >
        <div className={[styles.content, size === 'md' ? styles.md : ''].filter(Boolean).join(' ')}>
          {closable && (
              <button type="button" className={styles.close} aria-label={closeLabel} onClick={onClose}>
                ×
              </button>
          )}
          <h2 id={titleId} className={visibleTitle ? styles.title : 'visually-hidden'}>
            {title}
          </h2>
          {children}
        </div>
      </dialog>
  );
}
