import { useFacets } from '@/entities/product';
import { Button } from '@/shared/ui';
import { useCatalogFilters } from '../model/useCatalogFilters';
import { SellerFilter } from './SellerFilter';
import { PriceRange } from './PriceRange';
import styles from './Filters.module.css';
import { useTranslation } from 'react-i18next';
import {useCategories} from "@/entities/category";
import {flattenCategories} from "@/features/admin-categories/model/formValues.ts";

const toggleIn = <T,>(list: T[], item: T) =>
  list.includes(item) ? list.filter((i) => i !== item) : [...list, item];

const categoryTranslations: Record<string, string> = {
  electronics: 'catalog.electronics',
  appliances: 'catalog.appliances',
  fashion: 'catalog.fashion',
  home_garden: 'catalog.homeGarden',
  sports: 'catalog.sports',
  kids: 'catalog.kids',
  auto: 'catalog.auto',
};
export function FiltersPanel() {
    const {data, isError, isPending} = useCategories();
    const flattened = data? flattenCategories(data) : [];
  const { t } = useTranslation();
  const { filters, update, reset } = useCatalogFilters();
  const { data: facets } = useFacets(filters.category);

  return (
    <div className={styles.panel}>
        {isPending && <p role="status">Loading...</p>}
        {isError && <p role="alert">Error fetching categories.</p>}
      <SellerFilter value={filters.sellers} onChange={(sellers) => update({ sellers })} />
        {data && (
            <fieldset className={styles.group}>
                <legend className={styles.legend}>{t('catalog.category')}</legend>
                <label className={styles.check}>
                    <input
                        type="radio"
                        name="category"
                        checked={!filters.category}
                        onChange={() => update({ category: undefined })}
                    />
                    {t('catalog.allCategories')}
                </label>
                {flattened.map((c) => (
                    <label key={c.id} className={styles.check}>
                        <input
                            type="radio"
                            name="category"
                            checked={filters.category === c.slug}
                            onChange={() => update({ category: c.slug })}
                        />
                        {categoryTranslations[c.slug] ? t(categoryTranslations[c.slug]) : c.name}
                    </label>
                ))}
            </fieldset>
        )}

      {facets && facets.priceRange.max > facets.priceRange.min && (
        <PriceRange
          key={`${facets.priceRange.min}-${facets.priceRange.max}-${filters.min}-${filters.max}`}
          bounds={facets.priceRange}
          min={filters.min}
          max={filters.max}
          onCommit={(min, max) => update({ min, max })}
        />
      )}

      {facets && facets.brands.length > 0 && (
        <fieldset className={styles.group}>
          <legend className={styles.legend}>{t('catalog.brand')}</legend>
          {facets.brands.map((b) => (
            <label key={b} className={styles.check}>
              <input
                type="checkbox"
                checked={filters.brands.includes(b)}
                onChange={() => update({ brands: toggleIn(filters.brands, b) })}
              />
              {b}
            </label>
          ))}
        </fieldset>
      )}

      {facets && facets.conditions.length > 0 && (
        <fieldset className={styles.group}>
          <legend className={styles.legend}>{t('catalog.condition')}</legend>
          {facets.conditions.map((c) => (
            <label key={c} className={styles.check}>
              <input
                type="checkbox"
                checked={filters.conditions.includes(c)}
                onChange={() => update({ conditions: toggleIn(filters.conditions, c) })}
              />
              {c === 'new' ? t('catalog.new') : t('catalog.used')}
            </label>
          ))}
        </fieldset>
      )}

      <Button variant="ghost" onClick={reset}>
        {t('catalog.resetFilters')}
      </Button>
    </div>
  );
}
