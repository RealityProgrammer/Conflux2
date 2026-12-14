import { useMutation, type UseMutationOptions } from "@tanstack/react-query";
import { sessionUserService } from "../api/sessionUserService.ts";
import type { UpdateProfileResult } from "../api/types.ts";
import type { PresenceStatus } from "../graphql/types.ts";

interface UseUpdateProfileVariables {
  displayName?: string;
  pronouns?: string | null;
  biography?: string | null;
  manualPresenceStatus?: PresenceStatus;
  avatar?: File | null;
  banner?: File | null;
}

export default function useUpdateProfileMutation(
  options?: Omit<UseMutationOptions<UpdateProfileResult, Error, UseUpdateProfileVariables>, "mutationFn" | "mutationKey">
) {
  return useMutation<UpdateProfileResult, Error, UseUpdateProfileVariables>({
    mutationKey: useUpdateProfileMutation.key,
    mutationFn: async (variables: UseUpdateProfileVariables): Promise<UpdateProfileResult> => {
      return await sessionUserService.updateProfile(
        variables.displayName,
        variables.pronouns,
        variables.biography,
        variables.manualPresenceStatus,
        variables.avatar,
        variables.banner,
      );
    },
    ...options,
  });
}

useUpdateProfileMutation.key = ["useUpdateProfileMutation"];