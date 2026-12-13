import { Fragment, useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { Button, Select, Switch, TextField, type SelectOption } from '@/shared/ui';
import { useCategories, type CategoryInput } from '@/entities/category';
import {
    DATA_TYPES,
    LIMITS,
    createEmptyValues,
    findPath,
    hasErrors,
    newAttributeDraft,
    parentOptions,
    slugify,
    toAttributeInputs,
    toCategoryInput,
    validate,
    type AttributeDataType,
    type AttributeDraft,
    type AttributeErrors,
    type AttributeInput,
    type CategoryFormValues,
    type FormErrors,
} from '../model/formValues.ts';
import type { MappedCategoryError } from '../model/mapCategoryError.ts';
import styles from './CategoryForm.module.css';

interface CategoryFormProps {
    categoryId?: number;
    initialValues?: CategoryFormValues;
    submitLabel?: string;
    pendingLabel?: string;
    onSubmit: (input: CategoryInput, attributes: AttributeInput[]) => Promise<MappedCategoryError | null>;
    onCancel?: () => void;
}

const TYPE_OPTIONS: SelectOption[] = DATA_TYPES.map((type) => ({ value: type, label: type }));

const takesUnit = (type: AttributeDataType) => type === 'Text' || type === 'Number';

export function CategoryForm({
                                 categoryId,
                                 initialValues = createEmptyValues(),
                                 submitLabel = 'Save changes',
                                 pendingLabel = 'Saving…',
                                 onSubmit,
                                 onCancel,
                             }: CategoryFormProps) {
    const [values, setValues] = useState<CategoryFormValues>(initialValues);
    const [errors, setErrors] = useState<FormErrors>({});
    const [formError, setFormError] = useState<string | null>(null);
    const [isPending, setIsPending] = useState(false);
    const [attempt, setAttempt] = useState(0);
    const formRef = useRef<HTMLFormElement>(null);
    const pendingFocusKey = useRef<string | null>(null);

    const categories = useCategories();
    const tree = useMemo(() => categories.data ?? [], [categories.data]);
    const categoriesBlocked = categories.isPending || categories.isError;

    const parentSelectOptions = useMemo(
        () => parentOptions(tree, categoryId).map((o) => ({ value: String(o.id), label: o.label })),
        [tree, categoryId],
    );

    const title = values.name.trim() || 'New category';
    const parentPath = values.parentId ? (findPath(tree, Number(values.parentId)) ?? []) : [];
    const breadcrumb = [...parentPath.map((c) => c.name), title].join(' / ');

    useEffect(() => {
        if (attempt === 0) return;
        formRef.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus();
    }, [attempt]);

    useEffect(() => {
        const key = pendingFocusKey.current;
        if (!key) return;
        pendingFocusKey.current = null;
        formRef.current?.querySelector<HTMLElement>(`[data-attr-name="${key}"]`)?.focus();
    }, [values.attributes.length]);

    const setName = (name: string) => {
        setValues((prev) => ({ ...prev, name, slug: prev.slugEdited ? prev.slug : slugify(name) }));
        setErrors((prev) => ({ ...prev, name: undefined, ...(values.slugEdited ? {} : { slug: undefined }) }));
    };

    const setSlug = (slug: string) => {
        setValues((prev) => ({ ...prev, slug, slugEdited: slug !== '' }));
        setErrors((prev) => ({ ...prev, slug: undefined }));
    };

    const setParent = (parentId: string) => {
        setValues((prev) => ({ ...prev, parentId }));
        setErrors((prev) => ({ ...prev, parentId: undefined }));
    };

    const patchAttribute = (key: string, patch: Partial<AttributeDraft>) => {
        setValues((prev) => ({
            ...prev,
            attributes: prev.attributes.map((a) => (a.key === key ? { ...a, ...patch } : a)),
        }));
    };

    const clearAttributeError = (key: string, field: keyof AttributeErrors) => {
        setErrors((prev) => {
            const row = prev.attributes?.[key];
            if (!row?.[field]) return prev;
            const nextRow = { ...row };
            delete nextRow[field];
            return { ...prev, attributes: { ...prev.attributes, [key]: nextRow } };
        });
    };

    const editAttribute = (key: string, field: keyof AttributeErrors, patch: Partial<AttributeDraft>) => {
        patchAttribute(key, patch);
        clearAttributeError(key, field);
    };

    const changeType = (key: string, dataType: AttributeDataType) => {
        patchAttribute(key, { dataType, ...(takesUnit(dataType) ? {} : { unit: '' }) });
        clearAttributeError(key, 'allowedValues');
        clearAttributeError(key, 'unit');
    };

    const addAttribute = () => {
        const draft = newAttributeDraft();
        pendingFocusKey.current = draft.key;
        setValues((prev) => ({ ...prev, attributes: [...prev.attributes, draft] }));
    };

    const removeAttribute = (key: string) => {
        setValues((prev) => ({ ...prev, attributes: prev.attributes.filter((a) => a.key !== key) }));
        setErrors((prev) => {
            if (!prev.attributes?.[key]) return prev;
            const rest = { ...prev.attributes };
            delete rest[key];
            return { ...prev, attributes: rest };
        });
    };

    const handleSubmit = async (event: FormEvent) => {
        event.preventDefault();
        if (isPending || categoriesBlocked) return;

        const found = validate(values, tree, categoryId);
        setFormError(null);
        setErrors(found);
        if (hasErrors(found)) {
            setAttempt((n) => n + 1);
            return;
        }

        setIsPending(true);
        let result: MappedCategoryError | null = null;
        try {
            result = await onSubmit(toCategoryInput(values), toAttributeInputs(values));
        } finally {
            setIsPending(false);
        }

        if (result) {
            setErrors(result.fieldErrors);
            setFormError(result.formError);
            setAttempt((n) => n + 1);
        }
    };

    const renderRow = (attr: AttributeDraft, index: number) => {
        const rowErrors = errors.attributes?.[attr.key] ?? {};
        const rowName = attr.name.trim() || `attribute ${index + 1}`;
        const unitEnabled = takesUnit(attr.dataType);

        return (
            <Fragment key={attr.key}>
                <tr>
                    <td>
                        <TextField
                            label={`Name of ${rowName}`}
                            placeholder="Attribute name"
                            className={styles.cell}
                            data-attr-name={attr.key}
                            maxLength={LIMITS.attrNameMax}
                            value={attr.name}
                            error={rowErrors.name}
                            onChange={(e) => editAttribute(attr.key, 'name', { name: e.target.value })}
                        />
                    </td>
                    <td>
                        <TextField
                            label={`Unit of ${rowName}`}
                            placeholder="—"
                            className={styles.cell}
                            maxLength={LIMITS.unitMax}
                            disabled={!unitEnabled}
                            value={attr.unit}
                            error={rowErrors.unit}
                            onChange={(e) => editAttribute(attr.key, 'unit', { unit: e.target.value })}
                        />
                    </td>
                    <td>
                        <Select
                            label={`Type of ${rowName}`}
                            className={styles.cell}
                            options={TYPE_OPTIONS}
                            value={attr.dataType}
                            onChange={(e) => changeType(attr.key, e.target.value as AttributeDataType)}
                        />
                    </td>
                    <td>
                        <div className={styles.toggle}>
                            <Switch
                                label={`Filterable: ${rowName}`}
                                checked={attr.isFilterable}
                                onChange={(e) => patchAttribute(attr.key, { isFilterable: e.target.checked })}
                            />
                        </div>
                    </td>
                    <td>
                        <div className={styles.toggle}>
                            <Switch
                                label={`Comparable: ${rowName}`}
                                checked={attr.isComparable}
                                onChange={(e) => patchAttribute(attr.key, { isComparable: e.target.checked })}
                            />
                        </div>
                    </td>
                    <td>
                        <div className={styles.toggle}>
                            <Switch
                                label={`Required: ${rowName}`}
                                checked={attr.isRequired}
                                onChange={(e) => patchAttribute(attr.key, { isRequired: e.target.checked })}
                            />
                        </div>
                    </td>
                    <td>
                        <div className={styles.toggle}>
                            <Button
                                variant="ghost"
                                className={styles.remove}
                                aria-label={`Remove ${rowName}`}
                                onClick={() => removeAttribute(attr.key)}
                            >
                                ×
                            </Button>
                        </div>
                    </td>
                </tr>
                {attr.dataType === 'Select' && (
                    <tr className={styles.optionsRow}>
                        <td colSpan={7}>
                            <TextField
                                label={`Options for ${rowName}`}
                                visibleLabel
                                placeholder="Wired, Wireless"
                                className={styles.cell}
                                value={attr.allowedValues}
                                error={rowErrors.allowedValues}
                                onChange={(e) =>
                                    editAttribute(attr.key, 'allowedValues', { allowedValues: e.target.value })
                                }
                            />
                        </td>
                    </tr>
                )}
            </Fragment>
        );
    };

    return (
        <form ref={formRef} className={styles.form} onSubmit={handleSubmit} noValidate aria-busy={isPending}>
            <fieldset className={styles.fieldset} disabled={isPending}>
                <header className={styles.header}>
                    <div className={styles.heading}>
                        <h3 className={styles.title}>{title}</h3>
                        <p className={styles.breadcrumb}>{breadcrumb}</p>
                    </div>
                    <div className={styles.headerActions}>
                        {onCancel && (
                            <Button variant="ghost" onClick={onCancel}>
                                Cancel
                            </Button>
                        )}
                        <Button
                            variant="primary"
                            type="submit"
                            className={styles.save}
                            disabled={isPending || categoriesBlocked}
                        >
                            {isPending ? pendingLabel : submitLabel}
                        </Button>
                    </div>
                </header>

                {categories.isError && (
                    <div className={styles.muted} role="alert">
                        Couldn't load categories.{' '}
                        <Button variant="ghost" onClick={() => categories.refetch()}>
                            Try again
                        </Button>
                    </div>
                )}

                {formError && (
                    <p className={styles.formError} role="alert">
                        {formError}
                    </p>
                )}

                <div className={styles.row2}>
                    <TextField
                        label="Name"
                        visibleLabel
                        className={styles.pill}
                        maxLength={LIMITS.nameMax}
                        required
                        value={values.name}
                        error={errors.name}
                        onChange={(e) => setName(e.target.value)}
                    />
                    <TextField
                        label="Slug"
                        visibleLabel
                        className={styles.pill}
                        maxLength={LIMITS.slugMax}
                        required
                        autoCapitalize="none"
                        spellCheck={false}
                        value={values.slug}
                        error={errors.slug}
                        onChange={(e) => setSlug(e.target.value)}
                    />
                </div>

                <Select
                    label="Parent category"
                    visibleLabel
                    className={styles.pill}
                    options={parentSelectOptions}
                    placeholder="No parent (top level)"
                    value={values.parentId}
                    error={errors.parentId}
                    onChange={(e) => setParent(e.target.value)}
                />

                <section className={styles.attributes} aria-labelledby="category-attributes-title">
                    <div className={styles.attributesHeader}>
                        <h4 id="category-attributes-title" className={styles.sectionTitle}>
                            Attributes
                        </h4>
                        <Button variant="ghost" onClick={addAttribute}>
                            + Add attribute
                        </Button>
                    </div>
                    <p className={styles.muted}>Define the details sellers can add to this category.</p>

                    {values.attributes.length === 0 ? (
                        <p className={styles.muted}>No attributes yet.</p>
                    ) : (
                        <div className={styles.tableWrap}>
                            <table className={styles.table}>
                                <thead>
                                <tr>
                                    <th scope="col" className={styles.colName}>Name</th>
                                    <th scope="col" className={styles.colUnit}>Unit</th>
                                    <th scope="col" className={styles.colType}>Type</th>
                                    <th scope="col" className={styles.colToggle}>Filterable</th>
                                    <th scope="col" className={styles.colToggle}>Comparable</th>
                                    <th scope="col" className={styles.colToggle}>Required</th>
                                    <th scope="col" className={styles.colRemove}>
                                        <span className="visually-hidden">Remove</span>
                                    </th>
                                </tr>
                                </thead>
                                <tbody>{values.attributes.map(renderRow)}</tbody>
                            </table>
                        </div>
                    )}

                    <p className={styles.muted}>Changes apply to new and edited product listings.</p>
                </section>
            </fieldset>
        </form>
    );
}
