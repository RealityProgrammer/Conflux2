import { useQuery, type UseQueryResult } from "@tanstack/react-query";
import axios from "axios";

const MAX_PREVIEW_BYTES = 10_485_760; // limit preview to 10MB

export default function useFetchAttachmentContent(url?: string): UseQueryResult<Uint8Array, Error> {
  return useQuery({
    enabled: !!url && url.length > 0,
    queryKey: ["useFetchAttachmentContent", url],
    retry: false,
    queryFn: async ({ signal }): Promise<Uint8Array> => {
      const res = await axios.get<ArrayBuffer>(url!, {
        responseType: "arraybuffer",
        signal,
      });

      const buf = res.data;
      if (buf.byteLength > MAX_PREVIEW_BYTES) {
        throw new Error("File is too large to preview inline.");
      }

      const byteArray = new Uint8Array(buf, 0, Math.min(buf.byteLength, 4096));
      if (byteArray.includes(0)) {
        throw new Error("Binary file detected, text preview is unavailable.");
      }

      return byteArray;
    },
    staleTime: 5 * 60 * 1000,
  });
}