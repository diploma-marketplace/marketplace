import type { ComponentPropsWithoutRef } from 'react';
import styles from './Switch.module.css';

interface SwitchProps extends Omit<ComponentPropsWithoutRef<'input'>, 'type' | 'role'> {
    label: string;
    visibleLabel?: boolean;
}

export function Switch({ label, visibleLabel = false, className, ...rest }: SwitchProps) {
    return (
        <label className={[styles.root, className].filter(Boolean).join(' ')}>
            <input type="checkbox" role="switch" className={styles.input} {...rest} />
            <span className={styles.track} aria-hidden="true">
        <span className={styles.thumb} />
      </span>
            <span className={visibleLabel ? styles.text : 'visually-hidden'}>{label}</span>
        </label>
    );
}
