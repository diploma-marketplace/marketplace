import { useId, type ComponentPropsWithoutRef } from 'react';
import styles from './Select.module.css';

export interface SelectOption {
    value: string;
    label: string;
}

interface SelectProps extends Omit<ComponentPropsWithoutRef<'select'>, 'children'> {
    label: string;
    options: SelectOption[];
    placeholder?: string;
    error?: string;
    visibleLabel?: boolean;
}

export function Select({label, options, placeholder, error, visibleLabel = false, id, className, ...rest}: SelectProps) {
    const autoId = useId();
    const selectId = id ?? autoId;
    const errorId = `${selectId}-error`;

    return (
        <div className={styles.field}>
            <label htmlFor={selectId} className={visibleLabel ? styles.label : 'visually-hidden'}>
                {label}
            </label>
            <div className={styles.control}>
                <select
                    id={selectId}
                    className={[styles.select, error ? styles.invalid : '', className]
                        .filter(Boolean)
                        .join(' ')}
                    aria-invalid={error ? true : undefined}
                    aria-describedby={error ? errorId : undefined}
                    {...rest}
                >
                    {placeholder !== undefined && <option value="">{placeholder}</option>}
                    {options.map((option) => (
                        <option key={option.value} value={option.value}>
                            {option.label}
                        </option>
                    ))}
                </select>
            </div>
            {error && (
                <p id={errorId} className={styles.error}>
                    {error}
                </p>
            )}
        </div>
    );
}
