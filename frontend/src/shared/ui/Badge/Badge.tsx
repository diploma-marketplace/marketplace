import type { ReactNode } from 'react';
import styles from './Badge.module.css';

type Tone = 'neutral' | 'warning' | 'danger';

interface BadgeProps {
  tone?: Tone;
  children: ReactNode;
  size?: "sm" | "regular"
  variant?: 'default' | 'reportTag'
}

export function Badge({ tone = 'neutral', children, size = "regular", variant = "default"}: BadgeProps) {
  return <span className={[styles.badge, styles[tone], size === 'sm' ? styles.sm : '', variant == 'reportTag' ? styles.report : ''].join(' ')}>{children}</span>;
}
