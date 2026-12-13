import {useMutation} from "@tanstack/react-query";
import type {AttributeInput, CategoryAttribute} from "@/entities/category";
import {
    createCategoryAttribute,
    deleteCategoryAttribute,
    fetchCategoryAttributes,
    updateCategoryAttribute,
} from "@/entities/category/api/categoryAttributesApi.ts";
import {useInvalidateCategories} from "./useInvalidateCategories.ts";

const norm = (s: string) => s.trim().toLowerCase();

const isUnchanged = (current: CategoryAttribute, next: AttributeInput) =>
    current.name === next.name &&
    (current.unit ?? null) === next.unit &&
    current.dataType === next.dataType &&
    current.isFilterable === next.isFilterable &&
    current.isComparable === next.isComparable &&
    current.isRequired === next.isRequired &&
    current.allowedValues.join('\n') === next.allowedValues.join('\n');

export async function syncCategoryAttributes(categoryId: number, desired: AttributeInput[]) {
    const current = await fetchCategoryAttributes(categoryId);
    const byId = new Map(current.map((a) => [a.id, a]));
    const byName = new Map(current.map((a) => [norm(a.name), a]));

    const kept = new Set<number>();
    const updates: { existing: CategoryAttribute; input: AttributeInput }[] = [];
    const creates: AttributeInput[] = [];

    for (const input of desired) {
        const existing = (input.id !== undefined ? byId.get(input.id) : undefined) ?? byName.get(norm(input.name));
        if (existing && !kept.has(existing.id)) {
            kept.add(existing.id);
            if (!isUnchanged(existing, input)) updates.push({existing, input});
        } else {
            creates.push(input);
        }
    }

    for (const attr of current.filter((a) => !kept.has(a.id))) {
        await deleteCategoryAttribute(categoryId, attr.id);
    }
    for (const {existing, input} of updates) {
        await updateCategoryAttribute(categoryId, existing.id, input);
    }
    for (const input of creates) {
        await createCategoryAttribute(categoryId, input);
    }
}

export function useSyncCategoryAttributes() {
    const invalidate = useInvalidateCategories();
    return useMutation({
        mutationFn: ({categoryId, attributes}: { categoryId: number, attributes: AttributeInput[] }) =>
            syncCategoryAttributes(categoryId, attributes),
        onSettled: () => invalidate(),
    });
}