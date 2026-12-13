import { useMutation, type UseMutationOptions } from "@tanstack/react-query";
import type { ServerIdentityDto } from "../api/types.ts";
import { serverService } from "../api/serverService.ts";

export interface UseCreateServerVariables {
  idempotencyKey: string;
  name: string;
  avatar?: File;
}

export default function useCreateServerMutation(
  options?: Omit<
    UseMutationOptions<ServerIdentityDto, Error, UseCreateServerVariables>,
    "mutationFn" | "mutationKey"
  >,
) {
  return useMutation<ServerIdentityDto, Error, UseCreateServerVariables, unknown>({
    mutationKey: useCreateServerMutation.key,
    mutationFn: async (variables: UseCreateServerVariables) => {
      return await serverService.createServer(
        variables.idempotencyKey,
        variables.name,
        variables.avatar ?? undefined,
      );
    },
    ...options,
  });
}

useCreateServerMutation.key = ["useCreateServerMutation"];