import { useId, useRef, type KeyboardEvent, type ReactNode } from 'react';
import styles from './Tabs.module.css';

export interface TabItem {
  id: string;
  label: string;
  content: ReactNode;
}

interface TabsProps {
  items: TabItem[];
  value: string;
  onChange: (id: string) => void;
  label: string;
}

export function Tabs({ items, value, onChange, label }: TabsProps) {
  const baseId = useId();
  const tabRefs = useRef<Record<string, HTMLButtonElement | null>>({});

  const active = items.find((item) => item.id === value) ?? items[0];

  const focusTab = (index: number) => {
    const next = items[(index + items.length) % items.length];
    onChange(next.id);
    tabRefs.current[next.id]?.focus();
  };

  const handleKeyDown = (event: KeyboardEvent<HTMLButtonElement>, index: number) => {
    switch (event.key) {
      case 'ArrowRight':
        event.preventDefault();
        focusTab(index + 1);
        break;
      case 'ArrowLeft':
        event.preventDefault();
        focusTab(index - 1);
        break;
      case 'Home':
        event.preventDefault();
        focusTab(0);
        break;
      case 'End':
        event.preventDefault();
        focusTab(items.length - 1);
        break;
    }
  };

  return (
    <div>
      <div role="tablist" aria-label={label} className={styles.list}>
        {items.map((item, index) => {
          const selected = item.id === active.id;
          return (
            <button
              key={item.id}
              ref={(node) => {
                tabRefs.current[item.id] = node;
              }}
              type="button"
              role="tab"
              id={`${baseId}-tab-${item.id}`}
              aria-selected={selected}
              aria-controls={`${baseId}-panel-${item.id}`}
              tabIndex={selected ? 0 : -1}
              className={selected ? `${styles.tab} ${styles.tabActive}` : styles.tab}
              onClick={() => onChange(item.id)}
              onKeyDown={(event) => handleKeyDown(event, index)}
            >
              {item.label}
            </button>
          );
        })}
      </div>

      <div
        role="tabpanel"
        id={`${baseId}-panel-${active.id}`}
        aria-labelledby={`${baseId}-tab-${active.id}`}
        tabIndex={0}
        className={styles.panel}
      >
        {active.content}
      </div>
    </div>
  );
}
import type { KeyboardEvent, ReactNode } from 'react';
import styles from './Tabs.module.css';

export interface TabItem<T extends string = string> {
    id: T;
    label: string;
    count?: number;
}

interface TabsProps<T extends string> {
    items: TabItem<T>[];
    value: T;
    onChange: (id: T) => void;
    label: string;
    idPrefix: string;
    size?: 'md' | 'sm';
}

const tabId = (prefix: string, id: string) => `${prefix}-tab-${id}`;
const panelId = (prefix: string, id: string) => `${prefix}-panel-${id}`;

export function Tabs<T extends string>({items, value, onChange, label, idPrefix, size = 'md',}: TabsProps<T>) {
    const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
        if (items.length === 0) return;
        const index = items.findIndex((item) => item.id === value);
        let next: number;

        switch (event.key) {
            case 'ArrowRight':
                next = (index + 1) % items.length;
                break;
            case 'ArrowLeft':
                next = (index - 1 + items.length) % items.length;
                break;
            case 'Home':
                next = 0;
                break;
            case 'End':
                next = items.length - 1;
                break;
            default:
                return;
        }

        event.preventDefault();
        onChange(items[next].id);
        document.getElementById(tabId(idPrefix, items[next].id))?.focus();
    };

    return (
        <div
            role="tablist"
            aria-label={label}
            className={[styles.list, styles[size]].filter(Boolean).join(' ')}
            onKeyDown={handleKeyDown}
        >
            {items.map((item) => {
                const selected = item.id === value;
                return (
                    <button
                        key={item.id}
                        type="button"
                        role="tab"
                        id={tabId(idPrefix, item.id)}
                        aria-selected={selected}
                        aria-controls={selected ? panelId(idPrefix, item.id) : undefined}
                        tabIndex={selected ? 0 : -1}
                        className={[styles.tab, selected ? styles.active : ''].filter(Boolean).join(' ')}
                        onClick={() => onChange(item.id)}
                    >
                        {item.label}
                        {item.count ? <span className={styles.count}>{item.count}</span> : null}
                    </button>
                );
            })}
        </div>
    );
}

interface TabPanelProps {
    idPrefix: string;
    id: string;
    children: ReactNode;
}

export function TabPanel({ idPrefix, id, children }: TabPanelProps) {
    return (
        <div role="tabpanel" id={panelId(idPrefix, id)} aria-labelledby={tabId(idPrefix, id)}>
            {children}
        </div>
    );
}
