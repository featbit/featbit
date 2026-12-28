import { describe, expect, it } from "vitest"
import { ApiRequestError } from "@/lib/api/authenticated-api"
import { deleteErrorKey } from "./delete-error"

describe("deleteErrorKey", () => {
  it.each([
    ["groups", "GroupIsDefault"],
    ["policies", "PolicyIsDefault"],
  ] as const)(
    "shows the default permissions message for %s",
    (resource, code) => {
      const error = new ApiRequestError(422, "Unprocessable Entity", {
        errors: [code],
      })

      expect(deleteErrorKey(error, resource)).toBe(
        `iam.${resource}.usedInDefaultPermissions`
      )
    }
  )

  it("keeps the generic message for other deletion errors", () => {
    const error = new ApiRequestError(422, "Unprocessable Entity", {
      errors: ["CannotModifySysManagedPolicy"],
    })

    expect(deleteErrorKey(error, "policies")).toBe(
      "iam.policies.operationFailed"
    )
  })
})
