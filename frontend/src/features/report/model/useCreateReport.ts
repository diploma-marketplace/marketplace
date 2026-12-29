import {useMutation} from "@tanstack/react-query";
import {createReport} from "@/entities/report/api/reportsApi.ts";

export function useCreateReport() {
    return useMutation({
        mutationFn: createReport,
    });
}