import {useQuery} from "@tanstack/react-query";
import {fetchBrands} from "@/entities/brand/api/brandApi.ts";

export function useBrands() {
    return useQuery({
        queryKey: ['brands'],
        queryFn: ({signal}) => fetchBrands(signal)
    })
}