import {useQueryClient} from "@tanstack/react-query";

export function useInvalidateCategories() {
    const qc = useQueryClient()
    return () => Promise.all([
        qc.invalidateQueries({queryKey: ['categories']}),
        qc.invalidateQueries({queryKey: ['facets']}),
        qc.invalidateQueries({queryKey: ['products']}),
    ])
}