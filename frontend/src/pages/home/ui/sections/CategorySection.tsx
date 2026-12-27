import {CategoryCard, useCategories} from '@/entities/category';
import styles from './sections.module.css';

export function CategorySection() {
    const {data, isError, isPending} = useCategories();

  return (
    <section aria-labelledby="home-categories-title">
      <h2 id="home-categories-title" className="visually-hidden">
        Categories
      </h2>
        {isPending && <p role="status">Loading...</p>}
        {isError && <p role="alert">Error fetching categories.</p>}

        {data && (
            <div className={styles.categoryGrid}>
                {data.map((category) => (
                    <CategoryCard category={category} key={category.id} />
                ))}
            </div>
        )}
    </section>
  );
}
