import { useMutation, type UseMutationOptions } from "@tanstack/react-query";
import type { LoginResponse } from "../api/types.ts";
import { authService } from "../api/authService.ts";

export interface UseLoginMutationVariables {
  email: string;
  password: string;
}

export default function useLoginMutation(
  options?: Omit<UseMutationOptions<LoginResponse, Error, UseLoginMutationVariables>, "mutationKey" | "mutationFn">
) {
  return useMutation({
    mutationKey: useLoginMutation.key,
    mutationFn: async (variables: UseLoginMutationVariables): Promise<LoginResponse> => {
      return await authService.login(variables.email, variables.password);
    },
    ...options,
  });
}

useLoginMutation.key = ["useLoginMutation"];