import { Dialog, Label, Separator } from "radix-ui";
import IconButton from "./IconButton.tsx";
import { BsCheck2, BsChevronLeft, BsChevronRight, BsCopy, BsFileEarmarkText } from "react-icons/bs";
import { type MouseEvent, useRef, useState } from "react";
import { useEventListener } from "usehooks-ts";
import { FaDownload, FaXmark } from "react-icons/fa6";
import { type MediaGalleryElement, useMediaGalleryStore } from "../store/useMediaGalleryStore.ts";
import useFetchAttachmentContent from "../hooks/useFetchAttachmentContent.ts";
import Spinner from "./Spinner.tsx";
import { toast } from "react-toastify";
import CopyContentIconButton from "./CopyContentIconButton.tsx";

const IMAGE_SCALE_FACTOR = 3;

export default function MediaPreviewGallery() {
  const elements = useMediaGalleryStore((state) => state.elements);
  const viewIndex = useMediaGalleryStore((state) => state.viewIndex);
  const options = useMediaGalleryStore((state) => state.options);
  const clearElements = useMediaGalleryStore((state) => state.clearElements);
  const previousElement = useMediaGalleryStore((state) => state.previousElement);
  const nextElement = useMediaGalleryStore((state) => state.nextElement);

  const handlePrev = (e?: MouseEvent<HTMLButtonElement>) => {
    e?.preventDefault();
    e?.stopPropagation();

    previousElement();
  };

  const handleNext = (e?: MouseEvent<HTMLButtonElement>) => {
    e?.preventDefault();
    e?.stopPropagation();

    nextElement();
  };

  const handleDownload = async (e: MouseEvent<HTMLButtonElement>) => {
    if (!elements || !options?.downloadUrlProvider) return;

    e.preventDefault();
    e.stopPropagation();

    const link = document.createElement("a");
    link.href = await options.downloadUrlProvider(viewIndex);
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  };

  useEventListener("keydown", (e: KeyboardEvent) => {
    if (!open) return;

    if (e.key === "ArrowLeft") handlePrev();
    if (e.key === "ArrowRight") handleNext();
  });

  return (
    <Dialog.Root
      open={!!elements && elements.length > 0}
      onOpenChange={(open) => {
        if (!open) {
          clearElements();
        }
      }}
    >
      <Dialog.Portal>
        <Dialog.Title className="sr-only">Media preview gallery</Dialog.Title>

        <Dialog.Overlay className="backdrop-overlay" />

        <div className="absolute top-4 right-4 z-100 flex flex-row items-center gap-4 rounded-lg bg-gray-600 p-2">
          {options?.downloadUrlProvider && (
            <IconButton
              theme="default"
              className="cursor-pointer"
              onClick={handleDownload}
              isLoading={false}
            >
              <FaDownload className="size-7" />
            </IconButton>
          )}

          <Dialog.Close asChild>
            <IconButton theme="default" className="cursor-pointer">
              <FaXmark className="size-6" />
            </IconButton>
          </Dialog.Close>
        </div>

        {elements && elements.length > 1 && (
          <>
            <IconButton
              isLoading={false}
              theme="default"
              className="fixed top-1/2 left-4 z-60 -translate-y-1/2 rounded-full border-2 border-gray-600 bg-gray-700 p-2"
              onClick={handlePrev}
            >
              <BsChevronLeft className="size-7" />
            </IconButton>

            <IconButton
              isLoading={false}
              theme="default"
              className="fixed top-1/2 right-4 z-60 -translate-y-1/2 rounded-full border-2 border-gray-600 bg-gray-700 p-2"
              onClick={handleNext}
            >
              <BsChevronRight className="size-7" />
            </IconButton>
          </>
        )}

        <Dialog.Content className="fixed top-1/2 left-1/2 flex size-full -translate-x-1/2 -translate-y-1/2 scrollbar-none flex-row items-center justify-center gap-4 overflow-auto shadow-lg duration-200 outline-none">
          <AttachmentContent />
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}

function AttachmentContent() {
  const attachment = useMediaGalleryStore((state) => state.elements?.[state.viewIndex]);

  if (!attachment) return null;

  return (
    <>
      {attachment.contentType.startsWith("image") && !!attachment.src ? (
        <ZoomableImage key={attachment.id} src={attachment.src} />
      ) : attachment.contentType.startsWith("video") ? (
        <video
          src={attachment.src}
          controls
          autoPlay={false}
          className="h-auto max-h-[95vh] w-auto max-w-[95vw] object-contain"
        />
      ) : attachment.contentType.startsWith("audio") ? (
        <audio src={attachment.src} controls autoPlay={false} className="h-auto w-full max-w-[95vw]" />
      ) : (
        <FallbackAttachmentTypePreview attachment={attachment}/>
      )}
    </>
  );
}

function clamp(value: number, min: number, max: number) {
  return Math.min(Math.max(value, min), max);
}

function clampImagePanning(valueX: number, valueY: number, image: HTMLImageElement) {
  const maxPanX = Math.max(0, (image.offsetWidth * IMAGE_SCALE_FACTOR - window.innerWidth) / 2);
  const maxPanY = Math.max(0, (image.offsetHeight * IMAGE_SCALE_FACTOR - window.innerHeight) / 2);

  return [clamp(valueX, -maxPanX, maxPanX), clamp(valueY, -maxPanY, maxPanY)];
}

function ZoomableImage({ src }: { src: string }) {
  const imageRef = useRef<HTMLImageElement>(null);
  const [isZoomed, setIsZoomed] = useState(false);

  const [pan, setPan] = useState({ x: 0, y: 0 });
  const [isDragging, setIsDragging] = useState(false);
  const [startPos, setStartPos] = useState({ x: 0, y: 0 });

  const toggleZoom = (e: MouseEvent<HTMLImageElement>) => {
    if (e.button !== 0) return;

    if (isZoomed) {
      setIsZoomed(false);
      setPan({ x: 0, y: 0 });
    } else {
      if (!imageRef.current) {
        setIsZoomed(true);
        return;
      }

      const img = imageRef.current;
      const rect = img.getBoundingClientRect();

      const centerX = rect.left + rect.width / 2;
      const centerY = rect.top + rect.height / 2;

      const clickX = e.clientX - centerX;
      const clickY = e.clientY - centerY;

      const targetX = clickX * (1 - IMAGE_SCALE_FACTOR);
      const targetY = clickY * (1 - IMAGE_SCALE_FACTOR);

      const [clampedX, clampedY] = clampImagePanning(targetX, targetY, img);

      setPan({
        x: clampedX,
        y: clampedY,
      });

      setIsZoomed(true);
    }
  };

  const handleMouseDown = (e: MouseEvent<HTMLImageElement>) => {
    if (e.button === 1 && isZoomed) {
      e.preventDefault();
      setIsDragging(true);
      setStartPos({
        x: e.clientX - pan.x,
        y: e.clientY - pan.y,
      });
    }
  };

  const handleMouseMove = (e: MouseEvent<HTMLImageElement>) => {
    if (!isDragging || !isZoomed || !imageRef.current) return;

    // clamping the image movement
    const img = imageRef.current;

    const targetX = e.clientX - startPos.x;
    const targetY = e.clientY - startPos.y;

    const [clampedX, clampedY] = clampImagePanning(targetX, targetY, img);

    setPan({
      x: clampedX,
      y: clampedY,
    });
  };

  const handleMouseUp = (e: MouseEvent<HTMLImageElement>) => {
    if (e.button === 1) {
      setIsDragging(false);
    }
  };

  const handleMouseLeave = () => {
    if (isDragging) {
      setIsDragging(false);
    }
  };

  return (
    <img
      ref={imageRef}
      src={src}
      alt="Image"
      draggable={false}
      onClick={toggleZoom}
      onMouseDown={handleMouseDown}
      onMouseMove={handleMouseMove}
      onMouseUp={handleMouseUp}
      onMouseLeave={handleMouseLeave}
      className={`h-auto max-h-[95vh] w-auto max-w-[95vw] object-contain ${
        isDragging ? "cursor-grabbing" : isZoomed ? "cursor-zoom-out" : "cursor-zoom-in"
      }`}
      style={{
        transform: `translate(${pan.x}px, ${pan.y}px) scale(${isZoomed ? IMAGE_SCALE_FACTOR : 1})`,
        transition: isDragging ? "none" : "transform 0.3s cubic-bezier(0.2, 0, 0, 1)",
      }}
    />
  );
}

function FallbackAttachmentTypePreview({ attachment }: { attachment: MediaGalleryElement }) {
  const query = useFetchAttachmentContent(attachment.src);
  const decodedText = query.isSuccess && query.data && query.data.byteLength > 0 ? decodeWithBomDetection(query.data) : undefined;

  return (
    <div className="flex h-96 w-4/5 max-w-4xl overflow-hidden rounded-lg border border-gray-700 bg-gray-800 text-gray-300 shadow-lg">
      <div className="bg-gray-850/50 flex w-1/3 shrink-0 flex-col justify-between p-6">
        <div className="flex flex-col items-center text-center">
          <div className="flex size-16 items-center justify-center rounded-xl bg-gray-700/60 text-gray-200">
            <BsFileEarmarkText className="size-8" />
          </div>

          <span className="mt-4 line-clamp-2 w-full text-base font-semibold break-all text-white">
            Unrecognized attachment type
          </span>

          <Separator.Root
            orientation="horizontal"
            decorative
            className="horizontal-separator my-4 w-full"
          />

          <div className="w-full space-y-3 text-left text-sm">
            <div>
              <Label.Root className="label">Content Type</Label.Root>
              <p className="truncate font-mono text-gray-200">{attachment.contentType}</p>
            </div>

            {query.isSuccess && (
              <div>
                <Label.Root className="label">Size</Label.Root>
                <p className="truncate font-mono text-gray-200">
                  {query.data.byteLength} bytes
                </p>
              </div>
            )}
          </div>
        </div>
      </div>

      <Separator.Root orientation="vertical" decorative className="w-px shrink-0 bg-gray-700" />

      <div className="flex min-w-0 flex-1 flex-col bg-gray-900">
        <div className="flex h-9 shrink-0 items-center justify-between border-b border-gray-800 bg-gray-800/40 px-4">
          <span className="truncate font-mono text-xs text-gray-400">{attachment.fileName}</span>

          {decodedText && (
            <CopyContentIconButton content={decodedText.text} className={(mode) => `size-5 ${mode === "copied-check" ? "fill-emerald-500" : ""}`} />
          )}
        </div>

        <div className="flex-1 overflow-auto p-4">
          {query.isLoading ? (
            <div className="flex h-full items-center justify-center">
              <Spinner className="size-12 fill-white" />
            </div>
          ) : query.isError ? (
            <div className="flex h-full items-center justify-center">{query.error.message}</div>
          ) : query.isSuccess ? (
            <>
              {query.data.byteLength === 0 ? (
                <i>Empty file...</i>
              ) : (
                <pre className="font-mono text-sm leading-relaxed wrap-anywhere whitespace-pre-wrap text-gray-200">
                  {decodedText?.text ?? ""}
                </pre>
              )}
            </>
          ) : null}
        </div>
      </div>
    </div>
  );
}

const utf8Decoder = new TextDecoder("utf-8", { fatal: false });
const utf16LeDecoder = new TextDecoder("utf-16le", { fatal: false });
const utf16BeDecoder = new TextDecoder("utf-16be", { fatal: false });

export function decodeWithBomDetection(bytes: Uint8Array): {
  text: string;
  encoding: "utf-8" | "utf-16le" | "utf-16be";
  hasBom: boolean;
} {
  if (bytes.byteLength === 0) {
    return { text: "", encoding: "utf-8", hasBom: false };
  }

  // UTF-16 Little Endian BOM
  if (bytes.byteLength >= 2 && bytes[0] === 0xff && bytes[1] === 0xfe) {
    return {
      // has to strip lol
      text: utf16LeDecoder.decode(bytes.subarray(2)),
      encoding: "utf-16le",
      hasBom: true,
    };
  }

  // UTF-16 Big Endian BOM
  if (bytes.byteLength >= 2 && bytes[0] === 0xfe && bytes[1] === 0xff) {
    return {
      // has to strip too lol
      text: utf16BeDecoder.decode(bytes.subarray(2)),
      encoding: "utf-16be",
      hasBom: true,
    };
  }

  // UTF-8 BOM, it should automatically be stripped or sum idk
  if (bytes.byteLength >= 3 && bytes[0] === 0xef && bytes[1] === 0xbb && bytes[2] === 0xbf) {
    return {
      text: utf8Decoder.decode(bytes),
      encoding: "utf-8",
      hasBom: true,
    };
  }

  // Default fallback when no BOM is present
  return {
    text: utf8Decoder.decode(bytes),
    encoding: "utf-8",
    hasBom: false,
  };
}