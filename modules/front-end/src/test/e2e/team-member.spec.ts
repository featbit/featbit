import { expect, test } from "@playwright/test"
import {
  mockContextEndpoints,
  mockRuntimeEnv,
  setAuthenticatedUser,
  setCurrentContext,
} from "./helpers"

for (const lang of ["en", "zh"]) {
  test(`team shows the password only on account creation (${lang})`, async ({
    page,
  }) => {
    const manual = lang === "zh"
    const email = "new@example.test"
    const password = "example-only"
    await page.route("**/api/v1/**", (route) => route.fulfill({ status: 404 }))
    await mockRuntimeEnv(page, {
      API_URL: "http://localhost:5000",
      HOSTING_MODE: "self-hosted",
    })
    await mockContextEndpoints(page)
    await setAuthenticatedUser(page)
    await setCurrentContext(page)
    let copied = ""
    await page.exposeFunction("copyPassword", (value: string) => {
      copied = value
    })
    await page.addInitScript((manual) => {
      localStorage.setItem("featbit:theme", manual ? "dark" : "light")
      Object.defineProperty(navigator, "clipboard", {
        value: manual
          ? undefined
          : {
              writeText: Reflect.get(window, "copyPassword"),
            },
      })
    }, manual)
    await page.route("**/api/v1/policies?*", (route) =>
      route.fulfill({
        json: {
          success: true,
          data: { items: [{ id: "policy", name: "Developer" }], totalCount: 1 },
        },
      })
    )
    let created = false
    await page.route("**/api/v1/members?*", (route) => {
      const items = created
        ? [{ id: "member", email, name: "Member", groups: [] }]
        : []
      return route.fulfill({
        json: { success: true, data: { items, totalCount: items.length } },
      })
    })
    await page.route("**/api/v1/members/add", (route) => {
      expect(route.request().postDataJSON()).toEqual({
        email,
        policyIds: ["policy"],
        groupIds: [],
      })
      const initialPassword = created ? null : password
      created = true
      return route.fulfill({
        json: { success: true, data: { initialPassword } },
      })
    })
    await page.goto(`/${lang}/iam/team`)
    const add = { name: /^(Add member|添加成员)$/ }
    async function addMember() {
      await page.getByRole("button", add).first().click()
      const sheet = page.getByRole("dialog")
      await sheet.getByPlaceholder("new.user@acme.io").fill(email)
      await sheet
        .getByRole("button", { name: /^(Manage|管理)$/ })
        .first()
        .click()
      await page.getByRole("option", { name: "Developer" }).click()
      await page.keyboard.press("Escape")
      await sheet.getByRole("button", add).click()
    }

    await addMember()
    const dialog = page.getByRole("dialog", { name: /Member added|成员已添加/ })
    await expect(dialog.getByText(email)).toBeVisible()
    await page.keyboard.press("Escape")
    await page.mouse.click(10, 10)
    await expect(dialog.getByText(password)).toBeVisible()
    await expect(
      dialog.getByRole("button", { name: /Done|完成/ })
    ).toBeDisabled()
    await dialog.getByRole("button", { name: /Copy password|复制密码/ }).click()
    if (manual) {
      await expect(dialog.getByText(/手动复制/)).toBeVisible()
      await dialog.getByRole("button", { name: "我已保存密码" }).click()
    } else {
      await expect.poll(() => copied).toBe(password)
      await dialog.getByRole("button", { name: "Done" }).click()
    }
    await expect(page.getByRole("link", { name: email })).toBeVisible()
    await expect(
      page.getByRole("columnheader", { name: /Initial password|初始密码/ })
    ).toHaveCount(0)
    await expect(page.getByText(password)).toHaveCount(0)
    await addMember()
    await expect(page.getByText(/Operation succeeded|操作成功/)).toBeVisible()
    await expect(page.getByRole("dialog")).toHaveCount(0)
  })
}
