import { ApiRequestError } from "@/lib/api/authenticated-api"

export function deleteErrorKey(
  error: unknown,
  resource: "groups" | "policies"
) {
  const defaultCode =
    resource === "groups" ? "GroupIsDefault" : "PolicyIsDefault"
  const reason =
    error instanceof ApiRequestError && error.errors.includes(defaultCode)
      ? "usedInDefaultPermissions"
      : "operationFailed"

  return `iam.${resource}.${reason}` as const
}
