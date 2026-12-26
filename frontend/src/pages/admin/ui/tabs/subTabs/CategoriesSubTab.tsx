import styles from './SubTabs.module.css'
import {type Category, useCategories} from "@/entities/category";
import {Button, EmptyState, ErrorState, Skeleton} from "@/shared/ui";
import {CategoryEditor, CategoryNode, DeleteCategoryDialog} from "@/features/admin-categories";
import {flattenCategories} from "@/features/admin-categories/model/formValues.ts";
import {useMemo, useState} from "react";

export function CategoriesSubTab() {
    const {data, isPending, isError, isFetching, refetch} = useCategories()
    const showError = isError && !isFetching;
    const showLoading = isPending || (isError && isFetching);

    type Selection = { mode: 'edit'; id: number } | { mode: 'create'; parentId?: number } | null;

    const [selection, setSelection] = useState<Selection>(null);
    const [deletingCategory, setDeletingCategory] = useState<Category | null>(null);

    const selectedCategory = useMemo(
        () => selection?.mode === 'edit'
            ? flattenCategories(data ?? []).find((c) => c.id === selection.id)
            : undefined,
        [selection, data],
    );

    const handleSelect = (id: number) =>
        setSelection((prev) =>
            prev?.mode === 'edit' && prev.id === id ? null : {mode: 'edit', id});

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
                                selectedId={selection?.mode === 'edit' ? selection.id : undefined}
                                onSelect={handleSelect}
                                onDelete={(Category) => setDeletingCategory(Category)}
                                key={category.id}
                            />
                        ))}
                    </ul>
                )}
                <Button
                    variant="ghost"
                    onClick={() => {setSelection({mode: 'create', parentId: selectedCategory?.id})}}
                >{selection && selection.mode === 'edit' ? (
                    '+ Add subcategory'
                ) : (
                    '+ Add category'
                )}</Button>
            </div>
            <div className={styles.categoryActions}>
                {selection && (selection.mode === 'create' || selectedCategory) ? (
                    <CategoryEditor
                        key={selection.mode === 'edit' ? selection.id : `new-${selection.parentId ?? 'root'}`}
                        category={selectedCategory}
                        parentId={selection.mode === 'create' ? selection.parentId : undefined}
                        onSaved={(id) => setSelection({ mode: 'edit', id })}
                    />
                ) : (
                    <EmptyState title="Select a category" description="Pick one on the left to edit it, or add a new one." />
                )}
            </div>
            <DeleteCategoryDialog
                category={deletingCategory}
                onClose={() => setDeletingCategory(null)}
                onDeleted={(id) => {
                    if (selection?.mode === 'edit' && selection.id === id) setSelection(null);
                }}/>
        </div>
    )
}