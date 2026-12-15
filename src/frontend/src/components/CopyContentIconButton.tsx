import { useEffect, useState } from "react";
import { toast } from "react-toastify";
import { BsCheckLg, BsCopy } from "react-icons/bs";
import IconButton from "./IconButton.tsx";

interface CopyContentIconButtonProps {
  content: string;
  className?: (mode: "button" | "copied-check") => string;
}

export default function CopyContentIconButton({content, className}: CopyContentIconButtonProps) {
  const [isCopied, setIsCopied] = useState(false);

  const handleCopyContent = async () => {
    try {
      await navigator.clipboard.writeText(content);
      setIsCopied(true);
      await new Promise((resolve) => setTimeout(resolve, 3000));
      setIsCopied(false);
    } catch {
      toast.error("Failed to copy invitation link to clipboard, possible API error?");
    }
  };

  useEffect(() => {
    if (!isCopied) return;

    const timer = setTimeout(() => {
      setIsCopied(false);
    }, 3000);

    return () => clearTimeout(timer);
  }, [isCopied]);

  return (
    <>
      {isCopied ? (
        <BsCheckLg className={className?.("copied-check") ?? ""} />
      ) : (
        <IconButton
          className={className?.("button") ?? ""}
          theme="default"
          isLoading={false}
          onClick={handleCopyContent}
        >
          <BsCopy className="size-full" />
        </IconButton>
      )}
    </>
  );
}