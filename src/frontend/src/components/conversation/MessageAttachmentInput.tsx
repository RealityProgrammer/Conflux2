import type { ChangeEventHandler, RefObject } from "react";

interface MessageAttachmentInputProps {
  ref?: RefObject<HTMLInputElement | null>;
  onChange: ChangeEventHandler<HTMLInputElement, HTMLInputElement>;
}

export default function MessageAttachmentInput({ ref, onChange }: MessageAttachmentInputProps) {
  return (
    <input
      ref={ref}
      type="file"
      className="hidden"
      multiple
      hidden
      onChange={onChange}
    />
  );
}
