import { useMutation, type UseMutationOptions } from "@tanstack/react-query";
import type { RestoreAccountResponse } from "../api/types.ts";
import { authService } from "../api/authService.ts";

interface UseRestoreAccountVariables {
  restorationPassword: string;
  idempotencyKey: string;
}

export function useRestoreAccountMutation(
  options?: Omit<
    UseMutationOptions<RestoreAccountResponse, Error, UseRestoreAccountVariables>,
    "mutationKey" | "mutationFn"
  >,
) {
  return useMutation({
    mutationKey: useRestoreAccountMutation.key,
    mutationFn: async (variables: UseRestoreAccountVariables): Promise<RestoreAccountResponse> => {
      return await authService.restoreAccount(variables.restorationPassword, variables.idempotencyKey);
    },
    ...options,
  });
}

useRestoreAccountMutation.key = ["useRestoreAccountMutation"];
