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

for (const [mode, lang] of [
  ["self-hosted", "en"],
  ["self-hosted", "zh"],
  ["saas", "en"],
]) {
  test(`team password reset in ${mode} mode (${lang})`, async ({ page }) => {
    await page.addInitScript((dark) => {
      localStorage.setItem("featbit:theme", dark ? "dark" : "light")
    }, lang === "zh")
    await page.route("**/api/v1/**", (route) => route.fulfill({ status: 404 }))
    await mockRuntimeEnv(page, {
      API_URL: "http://localhost:5000",
      HOSTING_MODE: mode,
    })
    await mockContextEndpoints(page)
    await setAuthenticatedUser(page)
    await setCurrentContext(page)
    const items = [
      { id: "self", origin: "Local", email: "layout@featbit.com" },
      { id: "external", origin: "Sso", email: "sso@example.test" },
      { id: "member", origin: "Local", email: "member@example.test" },
    ].map((user) => ({ ...user, name: user.id, groups: [] }))
    await page.route("**/api/v1/members?*", (route) =>
      route.fulfill({
        json: { success: true, data: { items, totalCount: items.length } },
      })
    )
    const password = "new-example-only"
    let requests = 0
    await page.route("**/api/v1/members/member/reset-password", (route) => {
      expect(route.request().method()).toBe("POST")
      expect(route.request().postData()).toBeNull()
      requests++
      if (lang === "zh" && requests === 1) {
        return route.fulfill({
          status: 403,
          json: { success: false, errors: ["Forbidden"] },
        })
      }
      return route.fulfill({ json: { success: true, data: { password } } })
    })
    await page.goto(`/${lang}/iam/team`)
    const reset = { name: /^(Reset password|重置密码)$/ }
    const action = page.getByRole("menuitem", reset)
    for (const user of items) {
      const row = page.getByRole("row").filter({ hasText: user.email })
      const manage = row.getByRole("button", { name: /^(Manage|管理)$/ })
      const you = row.getByText(lang === "zh" ? "你" : "You", { exact: true })
      if (user.id === "self") {
        await expect(you).toBeVisible()
        await expect(
          row.getByRole("link", { name: /^(Details|详情)$/ })
        ).toHaveAttribute(
          "href",
          new RegExp(`^/${lang}/iam/team/self/permissions(?:[?]|$)`)
        )
        await expect(manage).toHaveCount(0)
        continue
      }
      await expect(you).toHaveCount(0)
      await manage.click()
      await expect(page.getByRole("menu")).toBeVisible()
      if (mode === "saas" || user.id !== "member") {
        await expect(action).toHaveCount(0)
        await page.keyboard.press("Escape")
        continue
      }
      await action.click()
      const confirm = page.getByRole("dialog", {
        name: /Reset password\?|重置密码？/,
      })
      await expect(confirm).toContainText(user.email)
      expect(requests).toBe(0)
      await confirm.getByRole("button", reset).click()
      if (lang === "zh") {
        await expect(
          page.getByText("你没有权限重置该成员的密码。")
        ).toBeVisible()
        await expect(page.getByText(password)).toHaveCount(0)
        await confirm.getByRole("button", reset).click()
      }
      const result = page.getByRole("dialog", {
        name: /Password reset|密码已重置/,
      })
      await expect(result.getByText(password)).toBeVisible()
      expect(requests).toBe(lang === "zh" ? 2 : 1)
      await result
        .getByRole("button", { name: /Copy password|复制密码/ })
        .click()
      await result
        .getByRole("button", {
          name: /Done|saved the password|完成|我已保存密码/,
        })
        .click()
      await expect(page.getByText(password)).toHaveCount(0)
    }
  })
}
