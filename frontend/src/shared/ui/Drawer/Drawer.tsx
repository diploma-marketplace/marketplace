import { useEffect, useId, useRef, type ReactNode } from 'react';
import styles from './Drawer.module.css';

interface DrawerProps {
    open: boolean;
    onClose: () => void;
    title: string;
    children: ReactNode;
    closeLabel?: string;
}

export function Drawer({ open, onClose, title, children, closeLabel = 'Close' }: DrawerProps) {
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
            <div className={styles.panel}>
                <div className={styles.header}>
                    <h2 id={titleId} className={styles.title}>
                        {title}
                    </h2>
                    <button type="button" className={styles.close} aria-label={closeLabel} onClick={onClose}>
                        ×
                    </button>
                </div>
                <div className={styles.body}>{open ? children : null}</div>
            </div>
        </dialog>
    );
}
