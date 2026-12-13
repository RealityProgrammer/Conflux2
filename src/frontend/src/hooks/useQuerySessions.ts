import { type UndefinedInitialDataOptions, useQuery, type UseQueryResult } from "@tanstack/react-query";
import { authService } from "../api/authService.ts";
import type { QuerySessionsResult } from "../api/types.ts";

export default function useQuerySessions(
  options?: Omit<UndefinedInitialDataOptions<QuerySessionsResult, Error>, "queryKey" | "queryFn">,
): UseQueryResult<QuerySessionsResult, Error> {
  return useQuery({
    queryKey: useQuerySessions.queryKey,
    queryFn: async (): Promise<QuerySessionsResult> => {
      return await authService.getSessions();
    },
    ...options,
  });
}

useQuerySessions.queryKey = ["useQuerySessions"];
