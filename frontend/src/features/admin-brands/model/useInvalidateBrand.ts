import {useQueryClient} from "@tanstack/react-query";

export function useInvalidateBrand() {
    const qc = useQueryClient();

    return () => Promise.all([
        qc.invalidateQueries({queryKey: ['categories']}),
        qc.invalidateQueries({queryKey: ['products']}),
        qc.invalidateQueries({queryKey: ['brands']}),
    ])
}