import styles from './SubTabs.module.css'
import {useCategories} from "@/entities/category";
import {ErrorState, Skeleton} from "@/shared/ui";
import {CategoryNode} from "@/features/admin-categories";

export function CategoriesSubTab() {
    const {data, isPending, isError, isFetching, refetch} = useCategories()
    const showError = isError && !isFetching;
    const showLoading = isPending || (isError && isFetching);

    return (
        <div className={styles.page}>
            {showLoading && (
                <div className={styles.grid} aria-busy="true">
                    {Array.from({ length: 6 }, (_, index) => (
                        <Skeleton key={index} height={120} />
                    ))}
                </div>
            )}
            {showError && <ErrorState message="Failed to load data." onRetry={() => refetch()} />}

            <div className={styles.categoriesList}>
                <h3 className={styles.title}>Categories</h3>
                <p className={styles.subtitle}>Organize your catalog.</p>
                {data && data.length > 0 && (
                    <ul className={styles.categories}>
                        {data.map((category) => (
                            <CategoryNode
                                category={category}
                            />
                        ))}
                    </ul>
                )}
            </div>
            <div className={styles.categoryActions}>

            </div>
        </div>
    )
}