import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { Button, Select, TextField, Textarea, type SelectOption } from '@/shared/ui';
import { useCategories, type Category } from '@/entities/category';
import type { Condition } from '@/entities/product';
import type { CategoryAttribute } from '../api/catalogRefsApi.ts';
import { useBrands, useCategoryAttributes } from '../model/useCatalogRefs.ts';
import {
    emptyValues,
    hasErrors,
    toPublishInput,
    validate,
    type FormErrors,
    type Photo,
    type ProductFormValues,
} from '../model/formValues.ts';
import type { MappedProductError } from '../model/mapProductError.ts';
import type { PublishInput } from '../model/usePublishProducts.ts';
import { PhotoUploader } from './PhotoUploader.tsx';
import styles from './ProductForm.module.css';

interface ProductFormProps {
    publisherName?: string;
    initialValues?: ProductFormValues;
    submitLabel?: string;
    pendingLabel?: string;
    onSubmit: (input: PublishInput, photos: Photo[]) => Promise<MappedProductError | null>;
    onCancel: () => void;
}

const CONDITION_OPTIONS: SelectOption[] = [
    { value: 'new', label: 'New' },
    { value: 'used', label: 'Used' },
];

const BOOLEAN_OPTIONS: SelectOption[] = [
    { value: 'true', label: 'Yes' },
    { value: 'false', label: 'No' },
];

interface CategoryPath {
    id: number;
    label: string;
    isLeaf: boolean;
}

function categoryPaths(nodes: Category[], path: string[] = []): CategoryPath[] {
    return nodes.flatMap((node) => {
        const trail = [...path, node.name];
        return [
            { id: node.id, label: trail.join(' › '), isLeaf: node.children.length === 0 },
            ...categoryPaths(node.children, trail),
        ];
    });
}

const attributeLabel = (attr: CategoryAttribute) =>
    `${attr.name}${attr.unit ? `, ${attr.unit}` : ''}${attr.isRequired ? ' *' : ''}`;

interface SpecsSectionProps {
    categoryName: string;
    attributes: CategoryAttribute[];
    values: Record<number, string>;
    errors: Record<number, string>;
    onChange: (attributeId: number, value: string) => void;
}

function SpecsSection({ categoryName, attributes, values, errors, onChange }: SpecsSectionProps) {
    const [added, setAdded] = useState<number[]>(() =>
        attributes.filter((a) => !a.isRequired && (values[a.id] ?? '').trim() !== '').map((a) => a.id),
    );
    const [picking, setPicking] = useState(false);

    const visible = attributes.filter((a) => a.isRequired || added.includes(a.id));
    const hidden = attributes.filter((a) => !a.isRequired && !added.includes(a.id));

    const renderField = (attr: CategoryAttribute) => {
        const common = {
            label: attributeLabel(attr),
            visibleLabel: true,
            value: values[attr.id] ?? '',
            error: errors[attr.id],
            required: attr.isRequired,
        };

        if (attr.dataType === 'Select' || attr.dataType === 'Boolean') {
            const options =
                attr.dataType === 'Boolean'
                    ? BOOLEAN_OPTIONS
                    : attr.allowedValues.map((v) => ({ value: v, label: v }));
            return (
                <Select
                    key={attr.id}
                    {...common}
                    className={styles.pill}
                    options={options}
                    placeholder="Select"
                    onChange={(e) => onChange(attr.id, e.target.value)}
                />
            );
        }

        return (
            <TextField
                key={attr.id}
                {...common}
                className={styles.pill}
                inputMode={attr.dataType === 'Number' ? 'decimal' : undefined}
                onChange={(e) => onChange(attr.id, e.target.value)}
            />
        );
    };

    return (
        <section className={styles.specs} aria-labelledby="specs-title">
            <div className={styles.specsHeader}>
                <h3 id="specs-title" className={styles.sectionTitle}>Specifications · {categoryName}</h3>
                {hidden.length > 0 && (
                    <Button variant="ghost" aria-expanded={picking} onClick={() => setPicking((p) => !p)}>
                        + Add
                    </Button>
                )}
            </div>

            {picking && hidden.length > 0 && (
                <Select
                    label="Add specification"
                    className={styles.pill}
                    options={hidden.map((a) => ({ value: String(a.id), label: attributeLabel(a) }))}
                    placeholder="Choose a specification"
                    value=""
                    onChange={(e) => {
                        if (!e.target.value) return;
                        setAdded((prev) => [...prev, Number(e.target.value)]);
                        setPicking(false);
                    }}
                />
            )}

            {visible.length === 0 ? (
                <p className={styles.muted}>This category has no required specifications.</p>
            ) : (
                <div className={styles.specGrid}>{visible.map(renderField)}</div>
            )}
        </section>
    );
}

export function ProductForm({
                                publisherName,
                                initialValues = emptyValues,
                                submitLabel = 'Publish product',
                                pendingLabel = 'Publishing…',
                                onSubmit,
                                onCancel,
                            }: ProductFormProps) {
    const [values, setValues] = useState<ProductFormValues>(initialValues);
    const [errors, setErrors] = useState<FormErrors>({});
    const [formError, setFormError] = useState<string | null>(null);
    const [isPending, setIsPending] = useState(false);
    const [attempt, setAttempt] = useState(0);
    const formRef = useRef<HTMLFormElement>(null);

    const categories = useCategories();
    const brands = useBrands();
    const categoryId = values.categoryId ? Number(values.categoryId) : undefined;
    const attributesQuery = useCategoryAttributes(categoryId);

    const allCategories = useMemo(() => categoryPaths(categories.data ?? []), [categories.data]);
    const categoryOptions = useMemo(
        () => allCategories.filter((c) => c.isLeaf).map((c) => ({ value: String(c.id), label: c.label })),
        [allCategories],
    );
    const currentCategory = allCategories.find((c) => String(c.id) === values.categoryId);
    const categoryHasSubcategories = currentCategory !== undefined && !currentCategory.isLeaf;
    const categorySelectOptions = useMemo(
        () =>
            categoryHasSubcategories
                ? [...categoryOptions, { value: String(currentCategory.id), label: `${currentCategory.label} (has subcategories)` }]
                : categoryOptions,
        [categoryOptions, categoryHasSubcategories, currentCategory],
    );
    const brandOptions = useMemo(
        () => (brands.data ?? []).map((b) => ({ value: String(b.id), label: b.name })),
        [brands.data],
    );
    const attributes = attributesQuery.data ?? [];
    const categoryName = categoryOptions.find((c) => c.value === values.categoryId)?.label.split(' › ').pop() ?? '';

    useEffect(() => {
        if (attempt === 0) return;
        formRef.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus();
    }, [attempt]);

    const set = <K extends keyof ProductFormValues>(key: K, value: ProductFormValues[K]) => {
        setValues((prev) => ({ ...prev, [key]: value }));
        if (key in errors) setErrors((prev) => ({ ...prev, [key]: undefined }));
    };

    const setCategory = (value: string) => {
        setValues((prev) => ({ ...prev, categoryId: value, specs: {} }));
        setErrors((prev) => ({ ...prev, categoryId: undefined, specs: undefined }));
    };

    const setSpec = (attributeId: number, value: string) => {
        setValues((prev) => ({ ...prev, specs: { ...prev.specs, [attributeId]: value } }));
        setErrors((prev) => {
            if (!prev.specs?.[attributeId]) return prev;
            const rest = { ...prev.specs };
            delete rest[attributeId];
            return { ...prev, specs: rest };
        });
    };

    const specsBlocked = categoryId !== undefined && (attributesQuery.isPending || attributesQuery.isError);

    const handleSubmit = async (event: FormEvent) => {
        event.preventDefault();
        if (isPending || specsBlocked) return;

        const found = validate(values, attributes);
        setFormError(null);
        setErrors(found);
        if (hasErrors(found)) {
            setAttempt((n) => n + 1);
            return;
        }

        setIsPending(true);
        const result = await onSubmit(toPublishInput(values, attributes), values.photos);
        setIsPending(false);

        if (result) {
            setErrors(result.fieldErrors);
            setFormError(result.formError);
            setAttempt((n) => n + 1);
        }
    };

    return (
        <form ref={formRef} className={styles.form} onSubmit={handleSubmit} noValidate aria-busy={isPending}>
            <fieldset className={styles.fieldset} disabled={isPending}>
                {publisherName && <p className={styles.publisher}>Published as {publisherName}</p>}

                <TextField
                    label="Title *"
                    visibleLabel
                    className={styles.pill}
                    placeholder="Enter product title"
                    maxLength={200}
                    required
                    value={values.title}
                    error={errors.title}
                    onChange={(e) => set('title', e.target.value)}
                />

                <Textarea
                    label="Description *"
                    visibleLabel
                    className={styles.area}
                    placeholder="Describe the product, its features, and what is included."
                    required
                    value={values.description}
                    error={errors.description}
                    onChange={(e) => set('description', e.target.value)}
                />

                <div className={styles.row2}>
                    <Select
                        label="Category *"
                        visibleLabel
                        className={styles.pill}
                        options={categorySelectOptions}
                        placeholder="Select category"
                        required
                        value={values.categoryId}
                        error={errors.categoryId}
                        onChange={(e) => setCategory(e.target.value)}
                    />
                    <Select
                        label="Brand"
                        visibleLabel
                        className={styles.pill}
                        options={brandOptions}
                        placeholder="No brand"
                        value={values.brandId}
                        onChange={(e) => set('brandId', e.target.value)}
                    />
                </div>

                {categoryHasSubcategories && (
                    <p className={styles.warning} role="status">
                        “{currentCategory.label}” now has subcategories, so products should be listed in one of
                        them. Choose a more specific category above.
                    </p>
                )}

                <div className={styles.row3}>
                    <TextField
                        label="Price, UAH *"
                        visibleLabel
                        className={styles.pill}
                        inputMode="decimal"
                        placeholder="0.00"
                        required
                        value={values.price}
                        error={errors.price}
                        onChange={(e) => set('price', e.target.value)}
                    />
                    <Select
                        label="Condition *"
                        visibleLabel
                        className={styles.pill}
                        options={CONDITION_OPTIONS}
                        value={values.condition}
                        onChange={(e) => set('condition', e.target.value as Condition)}
                    />
                    <TextField
                        label="Stock *"
                        visibleLabel
                        className={styles.pill}
                        inputMode="numeric"
                        required
                        value={values.stock}
                        error={errors.stock}
                        onChange={(e) => set('stock', e.target.value)}
                    />
                </div>

                <PhotoUploader
                    photos={values.photos}
                    onChange={(photos) => set('photos', photos)}
                    error={errors.photos}
                    disabled={isPending}
                />

                {categoryId !== undefined && (
                    attributesQuery.isPending ? (
                        <p className={styles.muted} role="status">Loading specifications…</p>
                    ) : attributesQuery.isError ? (
                        <div className={styles.muted} role="alert">
                            Couldn't load specifications.{' '}
                            <Button variant="ghost" onClick={() => attributesQuery.refetch()}>Try again</Button>
                        </div>
                    ) : (
                        <SpecsSection
                            key={categoryId}
                            categoryName={categoryName}
                            attributes={attributes}
                            values={values.specs}
                            errors={errors.specs ?? {}}
                            onChange={setSpec}
                        />
                    )
                )}

                <p className={styles.muted}>* Required fields</p>

                {formError && <p className={styles.formError} role="alert">{formError}</p>}

                <div className={styles.actions}>
                    <Button variant="ghost" onClick={onCancel}>Cancel</Button>
                    <Button
                        variant="primary"
                        type="submit"
                        className={styles.publish}
                        disabled={isPending || specsBlocked}
                    >
                        {isPending ? pendingLabel : submitLabel}
                    </Button>
                </div>
            </fieldset>
        </form>
    );
}