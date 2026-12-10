import {useQuery} from "@tanstack/react-query";
import {fetchCategories} from "./categoryApi.ts";

export function useCategories() {
    return useQuery({
        queryKey: ['categories'],
        queryFn: ({ signal }) => fetchCategories(signal)
    });
}