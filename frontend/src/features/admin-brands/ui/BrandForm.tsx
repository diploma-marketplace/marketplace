import {type FormEvent, useEffect, useRef, useState} from "react";
import {
    type FormErrors,
    type BrandFormValues,
    createEmptyValues,
    slugify, validate, hasErrors, toBrandInput, LIMITS
} from "@/features/admin-brands/model/formValues.ts";
import type {MappedBrandError} from "@/features/admin-brands/model/mapBrandError.ts";
import type {BrandInput, BrandStatus} from "@/entities/brand";
import {Button, Select, type SelectOption, TextField} from "@/shared/ui";
import styles from './BrandForm.module.css'

const STATUS_OPTIONS: SelectOption[] = [
    {value: "active", label: "Active"},
    {value: "inactive", label: "Inactive"},
];

interface BrandFormProps {
    initialValues?: BrandFormValues;
    submitLabel?: string;
    pendingLabel?: string;
    onSubmit: (input: BrandInput) => Promise<MappedBrandError | null>;
    onCancel: () => void;
}

export function BrandForm({initialValues = createEmptyValues(), submitLabel = "Save changes", pendingLabel = "Saving...", onSubmit, onCancel}: BrandFormProps) {
    const [values, setValues] = useState<BrandFormValues>(initialValues);
    const [errors, setErrors] = useState<FormErrors>({});
    const [formError, setFormError] = useState<string | null>(null);
    const [isPending, setIsPending] = useState(false);
    const [attempt, setAttempt] = useState(0);
    const formRef = useRef<HTMLFormElement>(null);

    useEffect(() => {
        if (attempt === 0) return;
        formRef.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus();
    }, [attempt]);

    const setName = (name: string) => {
        setValues((prev) => ({...prev, name, slug: prev.slugEdited ? prev.slug : slugify(name)}));
        setErrors((prev) => ({...prev, name: undefined, ...(values.slugEdited ? {} : {slug: undefined})}));
    };

    const setSlug = (slug: string) => {
        setValues((prev) => ({...prev, slug, slugEdited: slug !== ""}));
        setErrors((prev) => ({...prev, slug: undefined}));
    };

    const handleSubmit = async (event: FormEvent) => {
        event.preventDefault();
        if (isPending) return;

        const found = validate(values);
        setFormError(null);
        setErrors(found);
        if (hasErrors(found)) {
            setAttempt((n) => n + 1);
            return;
        }

        setIsPending(true);
        try {
            const result = await onSubmit(toBrandInput(values));
            if (result) {
                setErrors(result.fieldErrors);
                setFormError(result.formError);
                setAttempt((n) => n + 1);
            }
        } finally {
            setIsPending(false);
        }
    };

    return (
        <form ref={formRef} className={styles.form} onSubmit={handleSubmit} noValidate aria-busy={isPending}>
            <fieldset className={styles.fieldset} disabled={isPending}>
                {formError && <p className={styles.formError} role="alert">{formError}</p>}

                <TextField label="Brand name" visibleLabel required placeholder="Enter brand name"
                           maxLength={LIMITS.nameMax} value={values.name} error={errors.name}
                           onChange={(e) => setName(e.target.value)} />

                <TextField label="Slug" visibleLabel required placeholder="brand-slug"
                           maxLength={LIMITS.slugMax} autoCapitalize="none" spellCheck={false}
                           value={values.slug} error={errors.slug}
                           onChange={(e) => setSlug(e.target.value)} />

                <Select label="Status" visibleLabel options={STATUS_OPTIONS} value={values.status}
                        onChange={(e) => setValues((p) => ({...p, status: e.target.value as BrandStatus}))} />

                <div className={styles.actions}>
                    <Button variant="ghost" onClick={onCancel}>Cancel</Button>
                    <Button variant="primary" type="submit" disabled={isPending}>
                        {isPending ? pendingLabel : submitLabel}
                    </Button>
                </div>
            </fieldset>
        </form>
    );
}