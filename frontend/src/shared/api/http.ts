import { API_URL } from '@/shared/config/env';
import { ApiError } from './client';

export async function http<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(`${API_URL}${path}`, { credentials: 'include', ...init });
  if (!res.ok) throw new ApiError(res.status, 'HTTP_ERROR', `HTTP ${res.status}`);
  return res.json() as Promise<T>;
}
