import type {Category} from "../model/types";
import {http} from "@/shared/api/http.ts";

export async function fetchCategories(signal?: AbortSignal): Promise<Category[]> {
    return await http<Category[]>('/categories', {signal})
}