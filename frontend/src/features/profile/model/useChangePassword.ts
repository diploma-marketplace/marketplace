import { useMutation } from '@tanstack/react-query';
import { profileApi } from '@/features/profile/api/profileApi.ts';

export function useChangePassword() {
  return useMutation({ mutationFn: profileApi.changePassword });
}
