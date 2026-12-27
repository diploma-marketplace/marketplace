import {useQuery} from "@tanstack/react-query";
import {adminAnalyticsApi} from "@/features/admin-overview/api/adminAnalyticsApi.ts";

export function useAdminAnalytics(){
    return useQuery({
        queryKey: ['admin', 'analytics'],
        queryFn: ({signal}) => adminAnalyticsApi.get(signal),
    });
}