import { useMutation, type UseMutationOptions } from "@tanstack/react-query";
import { authService } from "../api/authService.ts";

interface UseRegisterAccountVariables {
  email: string;
  password: string;
}

export default function useRegisterAccountMutation(
  options?: Omit<UseMutationOptions<void, Error, UseRegisterAccountVariables>, "mutationKey" | "mutationFn">,
) {
  return useMutation<void, Error, UseRegisterAccountVariables>({
    mutationKey: useRegisterAccountMutation.key,
    mutationFn: async (variables: UseRegisterAccountVariables) => {
      await authService.register(variables.email, variables.password);
    },
    ...options,
  });
}

useRegisterAccountMutation.key = ["useRegisterAccountMutation"];