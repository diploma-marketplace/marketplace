import { useId, type ComponentPropsWithoutRef } from 'react';
import styles from './Textarea.module.css';

interface TextareaProps extends ComponentPropsWithoutRef<'textarea'> {
    label: string;
    error?: string;
    hint?: string;
    visibleLabel?: boolean;
}

export function Textarea({label, error, hint, visibleLabel = false, id, className, rows = 3, ...rest}: TextareaProps) {
    const autoId = useId();
    const fieldId = id ?? autoId;
    const errorId = `${fieldId}-error`;
    const hintId = `${fieldId}-hint`;
    const describedBy = [error ? errorId : null, hint ? hintId : null].filter(Boolean).join(' ');

    return (
        <div className={styles.field}>
            <label htmlFor={fieldId} className={visibleLabel ? styles.label : 'visually-hidden'}>
                {label}
            </label>
            <textarea
                id={fieldId}
                rows={rows}
                className={[styles.textarea, error ? styles.invalid : '', className]
                    .filter(Boolean)
                    .join(' ')}
                placeholder={visibleLabel ? undefined : label}
                aria-invalid={error ? true : undefined}
                aria-describedby={describedBy || undefined}
                {...rest}
            />
            {hint && (
                <p id={hintId} className={styles.hint}>
                    {hint}
                </p>
            )}
            {error && (
                <p id={errorId} className={styles.error}>
                    {error}
                </p>
            )}
        </div>
    );
}
