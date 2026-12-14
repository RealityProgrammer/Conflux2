import ValueRequirementsList from "./ValueRequirementsList.tsx";

interface PasswordRequirementsListProps {
  passwordValue: string;
  errorMessage: string | null;
}

export default function PasswordRequirementsList({
    passwordValue,
    errorMessage,
}: PasswordRequirementsListProps) {
  return (
    <ValueRequirementsList
      rules={[
        {
          label: "At least 8 characters",
          fulfilled: passwordValue.length >= 8,
          error: errorMessage?.includes("must be at least") || errorMessage?.includes("is required"),
        },
        {
          label: "Contain uppercase",
          fulfilled: /\p{Lu}/u.test(passwordValue),
          error: errorMessage?.includes("one uppercase") || errorMessage?.includes("is required"),
        },
        {
          label: "Contain numerical",
          fulfilled: /\p{N}/u.test(passwordValue),
          error: errorMessage?.includes("one digit") || errorMessage?.includes("is required"),
        },
        {
          label: "Contain special",
          fulfilled: /[^\p{L}\p{N}]/u.test(passwordValue),
          error: errorMessage?.includes("one non alphanumeric") || errorMessage?.includes("is required"),
        },
      ]}
      className="mt-2 grid grid-cols-2 gap-y-1"
    />
  );
}