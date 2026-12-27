import { mockCategories } from '../model/mocks';
import type {Category, CategoryInput} from '../model/types';
import {ApiError} from "@/shared/api";
import type {AttributeInput} from "@/features/admin-categories/model/formValues.ts";
import type {CategoryAttribute} from "@/features/admin-products/api/catalogRefsApi.ts";

function delay(ms: number, signal?: AbortSignal) {
    return new Promise<void>((resolve, reject) => {
        if (signal?.aborted) {
            reject(signal.reason);
            return;
        }
        const id = window.setTimeout(resolve, ms);
        signal?.addEventListener(
            'abort',
            () => {
                window.clearTimeout(id);
                reject(signal.reason);
            },
            { once: true },
        );
    });
}

/* ───────────── helpers ───────────── */

interface Located {
    node: Category;
    siblings: Category[];
}

function locate(nodes: Category[], id: number): Located | null {
    for (const node of nodes) {
        if (node.id === id) return { node, siblings: nodes };
        const inChildren = locate(node.children, id);
        if (inChildren) return inChildren;
    }
    return null;
}

const flatten = (nodes: Category[]): Category[] => nodes.flatMap((n) => [n, ...flatten(n.children)]);

const notFound = (what: string) => new ApiError(404, 'NOT_FOUND', `${what} was not found.`);

function assertSlugFree(slug: string, exceptId?: number) {
    if (flatten(mockCategories).some((c) => c.slug === slug && c.id !== exceptId)) {
        throw new ApiError(409, 'CATEGORY_SLUG_TAKEN', `Category with slug '${slug}' already exists.`);
    }
}

/* ───────────── attributes (kept per category) ───────────── */

const mockAttributes = new Map<number, CategoryAttribute[]>([
    [
        10, // Headphones
        [
            { id: 1, name: 'Driver size', unit: 'mm', dataType: 'Number', isRequired: true, isFilterable: true, isComparable: true, allowedValues: [] },
            { id: 2, name: 'Connection', unit: null, dataType: 'Select', isRequired: true, isFilterable: true, isComparable: true, allowedValues: ['Wired', 'Wireless'] },
            { id: 3, name: 'Battery life', unit: 'hours', dataType: 'Number', isRequired: false, isFilterable: true, isComparable: true, allowedValues: [] },
        ],
    ],
]);

let nextAttributeId = 100;

const toMockAttribute = (input: AttributeInput): CategoryAttribute => ({
    id: nextAttributeId++,
    name: input.name,
    unit: input.unit,
    dataType: input.dataType,
    isRequired: input.isRequired,
    isFilterable: input.isFilterable,
    isComparable: input.isComparable,
    allowedValues: [...input.allowedValues],
});

function assertAttributeNameFree(list: CategoryAttribute[], name: string, exceptId?: number) {
    if (list.some((a) => a.id !== exceptId && a.name.toLowerCase() === name.toLowerCase())) {
        throw new ApiError(409, 'ATTRIBUTE_ALREADY_EXISTS', `Attribute '${name}' already exists in this category.`);
    }
}

export async function mockFetchAttributes(categoryId: number, signal?: AbortSignal): Promise<CategoryAttribute[]> {
    await delay(150, signal);
    return structuredClone(mockAttributes.get(categoryId) ?? []);
}

export async function mockCreateAttribute(categoryId: number, input: AttributeInput): Promise<CategoryAttribute> {
    await delay(200);
    if (!locate(mockCategories, categoryId)) throw notFound('Category');
    const list = mockAttributes.get(categoryId) ?? [];
    assertAttributeNameFree(list, input.name);
    const attribute = toMockAttribute(input);
    mockAttributes.set(categoryId, [...list, attribute]);
    return structuredClone(attribute);
}

export async function mockUpdateAttribute(
    categoryId: number,
    attributeId: number,
    input: AttributeInput,
): Promise<CategoryAttribute> {
    await delay(200);
    const list = mockAttributes.get(categoryId) ?? [];
    const i = list.findIndex((a) => a.id === attributeId);
    if (i === -1) throw notFound('Attribute');
    assertAttributeNameFree(list, input.name, attributeId);
    list[i] = { ...toMockAttribute(input), id: attributeId };
    return structuredClone(list[i]);
}

export async function mockDeleteAttribute(categoryId: number, attributeId: number): Promise<void> {
    await delay(200);
    const list = mockAttributes.get(categoryId) ?? [];
    if (!list.some((a) => a.id === attributeId)) throw notFound('Attribute');
    mockAttributes.set(categoryId, list.filter((a) => a.id !== attributeId));
}

/* ───────────── Categories ───────────── */

export async function mockFetchCategories(signal?: AbortSignal): Promise<Category[]> {
    await delay(150, signal);
    return structuredClone(mockCategories);
}

let nextId = Math.max(...flatten(mockCategories).map((c) => c.id)) + 1;

export async function mockCreateCategory(input: CategoryInput, attributes: AttributeInput[] = []) {
    await delay(300);
    assertSlugFree(input.slug);

    let target = mockCategories;
    if (input.parentId != null) {
        const parent = locate(mockCategories, input.parentId);
        if (!parent) throw new ApiError(400, 'PARENT_CATEGORY_NOT_FOUND', `Parent category with ID ${input.parentId} does not exist.`);
        target = parent.node.children;
    }

    const category: Category = {
        id: nextId++,
        name: input.name,
        slug: input.slug,
        parentId: input.parentId ?? undefined,
        children: [],
    };
    target.unshift(category);
    mockAttributes.set(category.id, attributes.map(toMockAttribute));
    return { id: category.id };
}

export async function mockUpdateCategory(id: number, input: CategoryInput) {
    await delay(300);
    const found = locate(mockCategories, id);
    if (!found) throw notFound('Category');
    assertSlugFree(input.slug, id);

    const { node, siblings } = found;

    let target = mockCategories;
    if (input.parentId != null) {
        // Can't be its own parent or sit inside its own subtree (looking in node.children covers the subtree).
        if (input.parentId === id || locate(node.children, input.parentId)) {
            throw new ApiError(400, 'INVALID_PARENT_CATEGORY', 'A category cannot be placed inside itself or its own subcategories.');
        }
        const parent = locate(mockCategories, input.parentId);
        if (!parent) throw new ApiError(400, 'PARENT_CATEGORY_NOT_FOUND', `Parent category with ID ${input.parentId} does not exist.`);
        target = parent.node.children;
    }

    node.name = input.name;
    node.slug = input.slug;
    node.parentId = input.parentId ?? undefined;

    if (target !== siblings) {
        siblings.splice(siblings.indexOf(node), 1);
        target.unshift(node);
    }
    return { id };
}

export async function mockDeleteCategory(id: number) {
    await delay(300);
    const found = locate(mockCategories, id);
    if (!found) throw notFound('Category');
    if (found.node.children.length > 0) {
        throw new ApiError(400, 'CATEGORY_NOT_EMPTY', 'Cannot delete a category that contains subcategories or linked products.');
    }
    found.siblings.splice(found.siblings.indexOf(found.node), 1);
    mockAttributes.delete(id);
}