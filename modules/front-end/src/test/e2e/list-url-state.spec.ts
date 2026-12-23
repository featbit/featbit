import { expect, test } from "@playwright/test"
import {
  createLicense,
  mockContextEndpoints,
  mockRuntimeEnv,
  setAuthenticatedUser,
  setCurrentContext,
} from "./helpers"

test.beforeEach(async ({ page }) => {
  await page.clock.install()
  await mockRuntimeEnv(page, {
    API_URL: "http://localhost:5000",
    HOSTING_MODE: "self-hosted",
    VERSION: "e2e",
  })
  await mockContextEndpoints(page)
  await setAuthenticatedUser(page)
  await setCurrentContext(page)
  await page.route("**/api/v1/workspaces", (route) =>
    route.fulfill({
      json: {
        success: true,
        data: {
          id: "ws-1",
          key: "acme-workspace",
          name: "Acme Workspace",
          license: createLicense("Growth"),
        },
      },
    })
  )
})

const lists = [
  [
    "feature-flags",
    "envs/*/feature-flags",
    "name",
    "status=on&archived=true",
    { isEnabled: "true", isArchived: "true" },
  ],
  [
    "segments",
    "envs/*/segments",
    "name",
    "archived=true",
    { isArchived: "true" },
  ],
  [
    "experiments",
    "envs/*/experiments",
    "name",
    "flagId=flag-one",
    { flagId: "flag-one" },
  ],
  ["iam/team", "members", "searchText", "", {}],
  ["iam/groups", "groups", "name", "", {}],
  ["iam/policies", "policies", "name", "", {}],
  [
    "access-tokens",
    "access-tokens",
    "name",
    "type=Service&creatorId=creator-one&creatorName=Alice",
    { type: "Service", creatorId: "creator-one" },
  ],
  ["relay-proxies", "relay-proxies", "name", "", {}],
  [
    "webhooks",
    "webhooks",
    "name",
    "projectId=project-one",
    { projectId: "project-one" },
  ],
  ["workspace/global-users", "global-users", "name", "", {}],
  [
    "metrics",
    "envs/*/experiment-metrics",
    "searchText",
    "archived=true",
    { status: "archived" },
  ],
  [
    "layers",
    "envs/*/experiment-layers",
    "searchText",
    "archived=true",
    { status: "archived" },
  ],
] as const

for (const [path, endpoint, searchKey, filters, apiFilters] of lists) {
  test(`${path}: restores pagination and filters on direct entry and refresh`, async ({
    page,
  }) => {
    const requests: URLSearchParams[] = []
    await page.route(`**/api/v1/${endpoint}?*`, (route) => {
      requests.push(new URL(route.request().url()).searchParams)
      return route.fulfill({
        json: { success: true, data: { items: [], totalCount: 100 } },
      })
    })
    const url = `/en/${path}?name=checkout&page=3&pageSize=20${filters ? `&${filters}` : ""}`
    await page.goto(url)
    await expect.poll(() => requests.length).toBeGreaterThan(0)
    await expect(page.locator('input[value="checkout"]')).toBeVisible()
    await page.clock.runFor(1000)
    expect(new URL(page.url()).searchParams.get("page")).toBe("3")
    const beforeRefresh = requests.length
    await page.reload()
    await expect.poll(() => requests.length).toBeGreaterThan(beforeRefresh)
    for (const request of requests) {
      expect(request.get("pageIndex")).toBe("2")
      expect(request.get("pageSize")).toBe("20")
      expect(request.get(searchKey)).toBe("checkout")
      for (const [key, value] of Object.entries(apiFilters))
        expect(request.get(key)).toBe(value)
    }
  })
}

test("segments: detail tabs and return restore the complete list URL", async ({
  page,
}) => {
  const segment = {
    id: "segment-one",
    key: "checkout",
    name: "Checkout",
    description: "",
    type: "environment-specific",
    scopes: [],
    tags: [],
    included: [],
    excluded: [],
    rules: [],
    isArchived: false,
  }
  await page.route("**/api/v1/envs/*/segments?*", (route) =>
    route.fulfill({
      json: { success: true, data: { totalCount: 100, items: [segment] } },
    })
  )
  await page.route("**/api/v1/envs/*/segments/segment-one", (route) =>
    route.fulfill({ json: { success: true, data: segment } })
  )
  const url = "/en/segments?name=Checkout&page=3&pageSize=20"
  await page.goto(url)
  await page.getByRole("link", { name: "Checkout", exact: true }).click()
  await page.getByRole("link", { name: "Settings", exact: true }).click()
  await page.reload()
  await expect(
    page.getByRole("heading", { name: "Checkout", exact: true })
  ).toBeVisible()
  const backLink = page
    .locator("header")
    .getByRole("link", { name: "Segments", exact: true })
  await expect(backLink).toHaveAttribute("href", url)
  await backLink.click()
  await expect(page).toHaveURL(url)
  await expect(page.locator('input[value="Checkout"]')).toBeVisible()
  await page.clock.runFor(1000)
  await expect(page).toHaveURL(url)
})

test("experiments: loaded detail header restores pagination and all filters after refresh", async ({
  page,
}) => {
  const items = Array.from({ length: 120 }, (_, index) => ({
    id: `pagination-experiment-${index + 1}`,
    name: `Pagination experiment ${index + 1}`,
    description: "Pagination navigation fixture",
    stage: "hypothesis",
    flagId: "flag-one",
    flagKey: "checkout",
    flagName: "Checkout",
    runCount: 0,
    stateSummary: { hasLearning: false, runs: [] },
    experimentRuns: [],
    guardrailMetrics: [],
    createdAt: "2026-11-11T10:00:00Z",
    updatedAt: "2026-11-11T10:00:00Z",
  }))
  await page.route("**/api/v1/envs/*/experiments?*", (route) => {
    const params = new URL(route.request().url()).searchParams
    const start =
      Number(params.get("pageIndex")) * Number(params.get("pageSize"))
    return route.fulfill({
      json: {
        success: true,
        data: {
          totalCount: items.length,
          items: items.slice(start, start + Number(params.get("pageSize"))),
        },
      },
    })
  })
  await page.route(
    "**/api/v1/envs/*/experiments/pagination-experiment-41",
    (route) => route.fulfill({ json: { success: true, data: items[40] } })
  )
  await page.route("**/api/v1/envs/*/feature-flags?*", (route) =>
    route.fulfill({
      json: {
        success: true,
        data: {
          totalCount: 1,
          items: [{ id: "flag-one", key: "checkout", name: "Checkout" }],
        },
      },
    })
  )
  const url =
    "/en/experiments?name=Pagination&page=3&pageSize=20&stage=implementing&flagId=flag-one"
  await page.goto(url)
  await page
    .getByRole("link", { name: "Pagination experiment 41", exact: true })
    .click()
  await expect(
    page.getByRole("heading", { name: "Pagination experiment 41", exact: true })
  ).toBeVisible()
  await page.reload()
  await expect(
    page.getByRole("heading", { name: "Pagination experiment 41", exact: true })
  ).toBeVisible()
  await page
    .getByRole("link", { name: "Experiments", exact: true })
    .last()
    .click()
  await expect(page).toHaveURL(url)
  await expect(
    page.getByRole("link", { name: "Pagination experiment 41", exact: true })
  ).toBeVisible()
  await page.clock.runFor(1000)
  await expect(page).toHaveURL(url)
  await expect(page.locator('input[value="Pagination"]')).toBeVisible()
})

test("end users: restores the request cursor and clears it only when search changes", async ({
  page,
}) => {
  const cursor = {
    id: "00000000-0000-0000-0000-000000000001",
    updatedAt: "2026-11-11T10:00:00Z",
    direction: "forward",
  }
  const requests: Record<string, unknown>[] = []
  await page.route("**/api/v1/envs/*/end-users/list", (route) => {
    requests.push(route.request().postDataJSON())
    return route.fulfill({ json: { success: true, data: { items: [] } } })
  })
  await page.route("**/api/v1/envs/*/end-user-properties", (route) =>
    route.fulfill({ json: { success: true, data: [] } })
  )
  const params = new URLSearchParams({
    name: "checkout",
    pageSize: "20",
    cursor: JSON.stringify(cursor),
  })
  await page.goto(`/en/end-users?${params}`)
  await expect.poll(() => requests.length).toBeGreaterThan(0)
  await page.clock.runFor(1000)
  expect(
    requests.every(
      (request) => JSON.stringify(request.cursor) === JSON.stringify(cursor)
    )
  ).toBe(true)
  await page.reload()
  await expect(page.locator('input[value="checkout"]')).toBeVisible()
  await page.locator('input[value="checkout"]').fill("changed")
  await page.clock.runFor(1000)
  await expect.poll(() => requests.at(-1)?.searchText).toBe("changed")
  expect(requests.at(-1)?.cursor).toBeUndefined()
  expect(requests.at(-1)?.pageSize).toBe(20)
  expect(new URL(page.url()).searchParams.has("cursor")).toBe(false)
})

for (const refetchBeforeDeleteResponse of [false, true]) {
  test(`end users: deleting the last user on a cursor page recovers${refetchBeforeDeleteResponse ? " after a background refetch" : ""}`, async ({
    page,
  }) => {
    const cursor = {
      id: "00000000-0000-0000-0000-000000000001",
      updatedAt: "2026-11-11T10:00:00Z",
      direction: "forward",
    }
    const firstUser = { id: cursor.id, keyId: "first-user", name: "First user" }
    const lastUser = {
      id: "00000000-0000-0000-0000-000000000002",
      keyId: "last-user",
      name: "Last user",
    }
    let deleted = false
    let releaseDeleteResponse!: () => void
    const deleteResponse = new Promise<void>((resolve) => {
      releaseDeleteResponse = resolve
    })
    await page.route("**/api/v1/envs/*/end-user-properties", (route) =>
      route.fulfill({ json: { success: true, data: [] } })
    )
    await page.route("**/api/v1/envs/*/end-users/list", (route) => {
      const request = route.request().postDataJSON()
      const data = request.cursor
        ? deleted
          ? { items: [] }
          : {
              items: [lastUser],
              previousCursor: { ...cursor, direction: "backward" },
            }
        : { items: [firstUser], ...(deleted ? {} : { nextCursor: cursor }) }
      return route.fulfill({ json: { success: true, data } })
    })
    await page.route("**/api/v1/envs/*/end-users", async (route) => {
      expect(route.request().method()).toBe("DELETE")
      expect(route.request().postDataJSON()).toEqual([lastUser.keyId])
      deleted = true
      if (refetchBeforeDeleteResponse) await deleteResponse
      await route.fulfill({ json: { success: true, data: true } })
    })

    await page.goto("/en/end-users")
    await page.getByRole("button", { name: "Next", exact: true }).click()
    await expect(page.getByText(lastUser.keyId, { exact: true })).toBeVisible()
    await expect
      .poll(() => new URL(page.url()).searchParams.has("cursor"))
      .toBe(true)
    await page
      .getByRole("row")
      .filter({ hasText: lastUser.keyId })
      .getByRole("button", { name: "Delete", exact: true })
      .click()
    await page
      .getByRole("dialog", { name: "Delete end user?" })
      .getByRole("button", { name: "Delete", exact: true })
      .click()
    try {
      if (refetchBeforeDeleteResponse) {
        await expect.poll(() => deleted).toBe(true)
        await page.evaluate(() =>
          window.dispatchEvent(new Event("visibilitychange"))
        )
        await expect(
          page.getByText("No end users yet", { exact: true })
        ).toBeVisible()
      }
    } finally {
      releaseDeleteResponse()
    }
    await expect(page.getByText(firstUser.keyId, { exact: true })).toBeVisible()
    await expect
      .poll(() => new URL(page.url()).searchParams.has("cursor"))
      .toBe(false)
  })
}

test("flag compare: restores applied environments, filters and page without a mount reset", async ({
  page,
}) => {
  const requests: {
    targetEnvIds: string[]
    filter: Record<string, unknown>
  }[] = []
  await page.route("**/api/v1/envs/*/feature-flags/all-tags", (route) =>
    route.fulfill({ json: { success: true, data: ["release"] } })
  )
  await page.route(
    "**/api/v1/envs/*/feature-flags/compare-overview",
    (route) => {
      requests.push(route.request().postDataJSON())
      return route.fulfill({
        json: { success: true, data: { items: [], totalCount: 100 } },
      })
    }
  )
  const url =
    "/en/feature-flags/compare?name=checkout&tags=release&page=3&pageSize=20&targetEnvIds=env-staging-growth"
  await page.goto(url)
  await expect.poll(() => requests.length).toBeGreaterThan(0)
  await page.clock.runFor(1000)
  await expect(page).toHaveURL(url)
  const beforeRefresh = requests.length
  await page.reload()
  await expect.poll(() => requests.length).toBeGreaterThan(beforeRefresh)
  for (const request of requests) {
    expect(request.targetEnvIds).toEqual(["env-staging-growth"])
    expect(request.filter).toMatchObject({
      name: "checkout",
      tags: ["release"],
      pageIndex: 2,
      pageSize: 20,
    })
  }
})

test("webhooks: shows an unmatched project filter and lets users clear it", async ({
  page,
}) => {
  const requests: URLSearchParams[] = []
  await page.route("**/api/v1/webhooks?*", (route) => {
    requests.push(new URL(route.request().url()).searchParams)
    return route.fulfill({
      json: { success: true, data: { items: [], totalCount: 0 } },
    })
  })
  await page.goto(
    "/en/webhooks?name=checkout&page=3&pageSize=20&projectId=deleted-project"
  )
  const filter = page.getByRole("button", {
    name: "deleted-project",
    exact: true,
  })
  await expect(filter).toBeEnabled()
  expect(requests.at(-1)?.get("projectId")).toBe("deleted-project")
  await filter.click()
  await page.getByRole("option", { name: "All projects", exact: true }).click()
  await expect(
    page.getByRole("button", { name: "All projects", exact: true })
  ).toBeVisible()
  await expect.poll(() => requests.at(-1)?.get("projectId")).toBe("")
  expect(new URL(page.url()).searchParams.has("projectId")).toBe(false)
  expect(new URL(page.url()).searchParams.get("name")).toBe("checkout")
  expect(requests.at(-1)?.get("pageIndex")).toBe("0")
  await page.getByRole("button", { name: "All projects", exact: true }).click()
  await page
    .getByRole("option", { name: "Growth Platform", exact: true })
    .click()
  await expect(
    page.getByRole("button", { name: "Growth Platform", exact: true })
  ).toBeVisible()
  await expect
    .poll(() => requests.at(-1)?.get("projectId"))
    .toBe("project-growth")
})
