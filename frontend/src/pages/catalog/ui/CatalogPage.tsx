import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ProductCard, useProducts, type SortKey } from '@/entities/product';
import { useCatalogFilters } from '@/features/catalog-filters';
import { Button, Pagination, Skeleton, EmptyState, ErrorState } from '@/shared/ui';
import styles from './CatalogPage.module.css';

const SORT_OPTIONS: { value: SortKey; label: string }[] = [
  { value: 'popular', label: 'catalog.popular' },
  { value: 'price_asc', label: 'catalog.priceLowToHigh' },
  { value: 'price_desc', label: 'catalog.priceHighToLow' },
  { value: 'new', label: 'catalog.newest' },
];

export function CatalogPage() {
  const { t } = useTranslation();
  const { filters, update, reset } = useCatalogFilters();
  const [layout, setLayout] = useState<'grid' | 'list'>('grid');
  const { data, isPending, isError, isPlaceholderData, refetch, isFetching } = useProducts(filters);
  const isLoading = isPending || (isError && isFetching);
  const showError = isError && !isFetching;

  const pageCount = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 0;
  const gridClass = layout === 'grid' ? styles.grid : styles.list;

  const changePage = (page: number) => {
    update({ page });
    window.scrollTo({ top: 0 });
  };

  const hasFilters =
    Boolean(filters.category) ||
    filters.sellers.length > 0 ||
    filters.brands.length > 0 ||
    filters.conditions.length > 0 ||
    filters.min !== undefined ||
    filters.max !== undefined;

  const emptyAction = hasFilters
    ? { label: t('catalog.resetFilters'), onClick: reset }
    : filters.q
      ? { label: t('catalog.clearSearch'), onClick: () => update({ q: '' }) }
      : undefined;

  return (
    <div className={styles.page}>
      <h1 className="visually-hidden">Catalog</h1>

      <div className={styles.toolbar}>
        <p className={styles.count} aria-live="polite">
          {data ? t('catalog.productsCount', { count: data.total }) : t('catalog.loading')}
        </p>
        <label className={styles.sort}>
          {t('catalog.sort')}
          <select
            value={filters.sort}
            onChange={(e) => update({ sort: e.target.value as SortKey })}
          >
            {SORT_OPTIONS.map((o) => (
              <option key={o.value} value={o.value}>
                {t(o.label)}
              </option>
            ))}
          </select>
        </label>
        <div className={styles.layoutSwitch} role="group" aria-label={t('catalog.layout')}>
          <Button
            variant={layout === 'grid' ? 'primary' : 'ghost'}
            aria-pressed={layout === 'grid'}
            onClick={() => setLayout('grid')}
          >
            {t('catalog.grid')}
          </Button>
          <Button
            variant={layout === 'list' ? 'primary' : 'ghost'}
            aria-pressed={layout === 'list'}
            onClick={() => setLayout('list')}
          >
            {t('catalog.list')}
          </Button>
        </div>
      </div>

      {isLoading && (
        <div className={gridClass} aria-busy="true">
          {Array.from({ length: 8 }, (_, i) => (
            <Skeleton key={i} height={layout === 'grid' ? 240 : 120} />
          ))}
        </div>
      )}

      {showError && <ErrorState message={t('catalog.loadError')} onRetry={() => refetch()} />}

      {data && data.items.length === 0 && (
        <EmptyState
          title={
            filters.q ? t('catalog.nothingFoundFor', { q: filters.q }) : t('catalog.nothingFound')
          }
          description={hasFilters ? t('catalog.tryOtherFilters') : undefined}
          action={emptyAction}
        />
      )}

      {data && data.items.length > 0 && (
        <div className={`${gridClass} ${isPlaceholderData ? styles.stale : ''}`}>
          {data.items.map((p) => (
            <ProductCard key={p.id} product={p} layout={layout} />
          ))}
        </div>
      )}

      <Pagination page={filters.page} pageCount={pageCount} onChange={changePage} />
    </div>
  );
}
