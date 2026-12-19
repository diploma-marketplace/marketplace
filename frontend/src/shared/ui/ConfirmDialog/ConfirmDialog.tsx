import type { FormEvent, ReactNode } from 'react';
import { Button } from '../Button';
import { Modal } from '../Modal';
import styles from './ConfirmDialog.module.css';

interface ConfirmDialogProps {
    open: boolean;
    title: string;
    description?: ReactNode;
    children?: ReactNode;
    confirmLabel: string;
    cancelLabel: string;
    tone?: 'default' | 'danger';
    isPending?: boolean;
    confirmDisabled?: boolean;
    error?: string;
    closeLabel?: string;
    onConfirm: () => void;
    onClose: () => void;
    variant?: 'default' | 'form'
}

export function ConfirmDialog({open, title, description, children, confirmLabel, cancelLabel, tone = 'default', isPending = false, confirmDisabled = false, error, closeLabel, onConfirm, onClose, variant = 'default'}: ConfirmDialogProps) {
    const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();
        onConfirm();
    };

    return (
        <Modal
            open={open}
            onClose={onClose}
            title={title}
            size="md"
            visibleTitle
            closable
            closeLabel={closeLabel}
            variant={variant}
        >
            {open && (
                <form className={styles.form} onSubmit={handleSubmit}>
                    {description && <p className={styles.description}>{description}</p>}
                    {children}
                    {error && (
                        <p role="alert" className={styles.error}>
                            {error}
                        </p>
                    )}
                    <div className={styles.actions}>
                        <Button variant="ghost" onClick={onClose} disabled={isPending}>
                            {cancelLabel}
                        </Button>
                        <Button
                            variant={tone === 'danger' ? 'danger' : 'primary'}
                            type="submit"
                            disabled={isPending || confirmDisabled}
                        >
                            {confirmLabel}
                        </Button>
                    </div>
                </form>
            )}
        </Modal>
    );
}
