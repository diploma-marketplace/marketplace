import type { ReactNode } from 'react';
import styles from './Badge.module.css';

type Tone = 'neutral' | 'warning' | 'danger';

interface BadgeProps {
  tone?: Tone;
  children: ReactNode;
  size?: "sm" | "regular"
}

export function Badge({ tone = 'neutral', children, size = "regular" }: BadgeProps) {
  return <span className={[styles.badge, styles[tone], size === 'sm' ? styles.sm : ''].join(' ')}>{children}</span>;
}
