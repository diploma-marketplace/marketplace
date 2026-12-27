import { useMemo } from 'react';
import { useCategories, useCategoryAttributes, type AttributeInput, type Category, type CategoryInput } from '@/entities/category';
import { Button } from '@/shared/ui';
import { createEmptyValues, toFormValues } from '../model/formValues.ts';
import { mapCategoryError } from '../model/mapCategoryError.ts';
import { useCreateCategory } from '../model/useCreateCategory.ts';
import { useSyncCategoryAttributes } from '../model/useSyncCategoryAttributes.ts';
import { useUpdateCategory } from '../model/useUpdateCategory.ts';
import { CategoryForm } from './CategoryForm.tsx';
import styles from './CategoryForm.module.css';

interface CategoryEditorProps {
    /** Category being edited. Leave undefined to create a new one. */
    category?: Category;
    /** Create mode only: preselected parent ("Add subcategory"). */
    parentId?: number;
    /** Called after a successful save with the saved category's id. */
    onSaved?: (id: number) => void;
}
export function CategoryEditor({ category, parentId, onSaved }: CategoryEditorProps) {
    const categories = useCategories();
    const attributes = useCategoryAttributes(category?.id);
    const create = useCreateCategory();
    const update = useUpdateCategory();
    const syncAttributes = useSyncCategoryAttributes();

    const initialValues = useMemo(() => {
        if (!category) return createEmptyValues(parentId);
        if (!attributes.data || !categories.data) return undefined;
        return toFormValues(category, attributes.data, categories.data);
    }, [category, parentId, attributes.data, categories.data]);

    const submit = async (input: CategoryInput, attrs: AttributeInput[]) => {
        try {
            if (category) {
                await update.mutateAsync({ id: category.id, input });
                await syncAttributes.mutateAsync({ categoryId: category.id, attributes: attrs });
                onSaved?.(category.id);
            } else {
                const { id } = await create.mutateAsync({ input, attributes: attrs });
                onSaved?.(id);
            }
            return null;
        } catch (error) {
            return mapCategoryError(error);
        }
    };

    if (category && attributes.isError) {
        return (
            <div className={styles.muted} role="alert">
                Couldn't load this category's attributes.{' '}
                <Button variant="ghost" onClick={() => attributes.refetch()}>Try again</Button>
            </div>
        );
    }
    if (!initialValues) {
        return <p className={styles.muted} role="status">Loading category…</p>;
    }

    return (
        <CategoryForm
            categoryId={category?.id}
            initialValues={initialValues}
            submitLabel={category ? 'Save changes' : 'Create category'}
            pendingLabel={category ? 'Saving…' : 'Creating…'}
            onSubmit={submit}
        />
    );
}