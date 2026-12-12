import { useQueryClient } from '@tanstack/react-query';

export function useInvalidateProducts() {
    const qc = useQueryClient();
    return (id?: number) => {
        qc.invalidateQueries({ queryKey: ['products'] });
        qc.invalidateQueries({ queryKey: ['facets'] });
        if (id) {
            qc.invalidateQueries({ queryKey: ['product', id, 'quick-view'] });
            qc.invalidateQueries({ queryKey: ['product', id, 'details'] });
        }
    };
}
