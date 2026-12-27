import type {
    AttributeDataType,
    AttributeInput,
    Category,
    CategoryAttribute,
    CategoryInput,
} from '@/entities/category';

export type { AttributeDataType, AttributeInput };

export const LIMITS = {
    nameMin: 2,
    nameMax: 120,
    slugMin: 2,
    slugMax: 120,
    attrNameMax: 100,
    unitMax: 32,
    optionMax: 100,
    optionsMax: 50,
} as const;

export const DATA_TYPES: AttributeDataType[] = ['Text', 'Number', 'Boolean', 'Select'];

export interface AttributeDraft {
    key: string;
    id?: number;
    name: string;
    unit: string;
    dataType: AttributeDataType;
    allowedValues: string;
    isFilterable: boolean;
    isComparable: boolean;
    isRequired: boolean;
}

export interface CategoryFormValues {
    name: string;
    slug: string;
    slugEdited: boolean;
    parentId: string;
    attributes: AttributeDraft[];
}

let draftSeq = 0;
export const newDraftKey = () => `new-${++draftSeq}`;

export function newAttributeDraft(): AttributeDraft {
    return {
        key: newDraftKey(),
        name: '',
        unit: '',
        dataType: 'Text',
        allowedValues: '',
        isFilterable: false,
        isComparable: false,
        isRequired: false,
    };
}

export function createEmptyValues(parentId?: number): CategoryFormValues {
    return {
        name: '',
        slug: '',
        slugEdited: false,
        parentId: parentId !== undefined ? String(parentId) : '',
        attributes: [],
    };
}

function toDraft(attr: CategoryAttribute): AttributeDraft {
    return {
        key: `attr-${attr.id}`,
        id: attr.id,
        name: attr.name,
        unit: attr.unit ?? '',
        dataType: attr.dataType,
        allowedValues: attr.allowedValues.join(', '),
        isFilterable: attr.isFilterable,
        isComparable: attr.isComparable,
        isRequired: attr.isRequired,
    };
}

export function toFormValues(category: Category, attributes: CategoryAttribute[], tree: Category[]): CategoryFormValues {
    const path = findPath(tree, category.id);
    const parentId = category.parentId ?? (path && path.length > 1 ? path[path.length - 2].id : undefined);
    return {
        name: category.name,
        slug: category.slug,
        slugEdited: true,
        parentId: parentId !== undefined ? String(parentId) : '',
        attributes: attributes.map(toDraft),
    };
}

export function flattenCategories(nodes: Category[]): Category[] {
    return nodes.flatMap((node) => [node, ...flattenCategories(node.children)]);
}

export function findPath(nodes: Category[], id: number, path: Category[] = []): Category[] | null {
    for (const node of nodes) {
        const next = [...path, node];
        if (node.id === id) return next;
        const found = findPath(node.children, id, next);
        if (found) return found;
    }
    return null;
}

export interface ParentOption {
    id: number;
    label: string;
}

export function parentOptions(nodes: Category[], excludeId?: number, path: string[] = []): ParentOption[] {
    return nodes.flatMap((node) => {
        if (node.id === excludeId) return [];
        const trail = [...path, node.name];
        return [{ id: node.id, label: trail.join(' › ') }, ...parentOptions(node.children, excludeId, trail)];
    });
}

export function slugify(name: string): string {
    return name
        .normalize('NFKD')
        .replace(/[\u0300-\u036f]/g, '')
        .toLowerCase()
        .replace(/[^a-z0-9]+/g, '-')
        .replace(/^-+|-+$/g, '')
        .slice(0, LIMITS.slugMax);
}

export function parseAllowedValues(raw: string): string[] {
    return raw
        .split(/[,\n]/)
        .map((v) => v.trim())
        .filter(Boolean);
}

export interface AttributeErrors {
    name?: string;
    unit?: string;
    allowedValues?: string;
}

export interface FormErrors {
    name?: string;
    slug?: string;
    parentId?: string;
    attributes?: Record<string, AttributeErrors>;
}

const SLUG_RE = /^[a-z0-9]+(?:[-_][a-z0-9]+)*$/;

export function validate(values: CategoryFormValues, tree: Category[], categoryId?: number): FormErrors {
    const errors: FormErrors = {};
    const name = values.name.trim();
    const slug = values.slug.trim();

    if (name.length < LIMITS.nameMin || name.length > LIMITS.nameMax) {
        errors.name = `Enter a name of ${LIMITS.nameMin}–${LIMITS.nameMax} characters.`;
    }

    if (slug === '') {
        errors.slug = 'Enter a slug.';
    } else if (slug.length < LIMITS.slugMin || slug.length > LIMITS.slugMax || !SLUG_RE.test(slug)) {
        errors.slug = 'Use lowercase letters, digits, hyphens and undercores only (e.g. wireless-headphones).';
    } else {
        const clash = flattenCategories(tree).find((c) => c.id !== categoryId && c.slug === slug);
        if (clash) errors.slug = `This slug is already used by “${clash.name}”.`;
    }

    if (values.parentId && categoryId !== undefined) {
        const parentPath = findPath(tree, Number(values.parentId));
        if (parentPath?.some((c) => c.id === categoryId)) {
            errors.parentId = 'A category can’t be placed inside itself or its own subcategories.';
        }
    }

    const attributeErrors: Record<string, AttributeErrors> = {};
    const seenNames = new Set<string>();

    for (const attr of values.attributes) {
        const row: AttributeErrors = {};
        const attrName = attr.name.trim();

        if (attrName === '') {
            row.name = 'Enter a name.';
        } else if (attrName.length > LIMITS.attrNameMax) {
            row.name = `Use at most ${LIMITS.attrNameMax} characters.`;
        } else if (seenNames.has(attrName.toLowerCase())) {
            row.name = 'Names must be unique within a category.';
        }
        if (attrName !== '') seenNames.add(attrName.toLowerCase());

        if (attr.unit.trim().length > LIMITS.unitMax) {
            row.unit = `Use at most ${LIMITS.unitMax} characters.`;
        }

        if (attr.dataType === 'Select') {
            const options = parseAllowedValues(attr.allowedValues);
            const lower = options.map((o) => o.toLowerCase());
            if (options.length < 2) {
                row.allowedValues = 'Add at least two options, separated by commas.';
            } else if (options.length > LIMITS.optionsMax) {
                row.allowedValues = `Use at most ${LIMITS.optionsMax} options.`;
            } else if (options.some((o) => o.length > LIMITS.optionMax)) {
                row.allowedValues = `Each option can be at most ${LIMITS.optionMax} characters.`;
            } else if (new Set(lower).size !== lower.length) {
                row.allowedValues = 'Options must be different from each other.';
            }
        }

        if (Object.keys(row).length > 0) attributeErrors[attr.key] = row;
    }
    if (Object.keys(attributeErrors).length > 0) errors.attributes = attributeErrors;

    return errors;
}

export const hasErrors = (errors: FormErrors) => Object.values(errors).some((v) => v !== undefined);

export function toCategoryInput(values: CategoryFormValues): CategoryInput {
    return {
        name: values.name.trim(),
        slug: values.slug.trim(),
        parentId: values.parentId ? Number(values.parentId) : undefined,
    };
}

export function toAttributeInputs(values: CategoryFormValues): AttributeInput[] {
    return values.attributes.map((attr) => {
        const takesUnit = attr.dataType === 'Text' || attr.dataType === 'Number';
        return {
            id: attr.id,
            name: attr.name.trim(),
            unit: takesUnit && attr.unit.trim() !== '' ? attr.unit.trim() : null,
            dataType: attr.dataType,
            allowedValues: attr.dataType === 'Select' ? parseAllowedValues(attr.allowedValues) : [],
            isFilterable: attr.isFilterable,
            isComparable: attr.isComparable,
            isRequired: attr.isRequired,
        };
    });
}