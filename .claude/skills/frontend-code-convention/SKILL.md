---
name: frontend-code-convention
description: Architecture, design patterns and code conventions for the FeatBit React and TypeScript UI. Use before writing or changing code under modules/front-end, including routes, components, API calls, forms and tests. Use when deciding where to share UI or logic across pages and features, extracting reusable components or reducing duplication.
---

# FeatBit front-end code convention

**Start with a sibling feature.** Match both the interaction and its scope (workspace, organization or
environment). Trace one operation from the page through its API call and back to the UI. Reuse the
existing components, helpers and tests. Keep a new abstraction local until there is a shared need.

## Step 0 — choose the right example

Paths below are relative to `modules/front-end/`. Read `AGENTS.md` first. Use `PRODUCT.md` for context,
`DESIGN.md` and the matching spec and screenshots in `design/` for UI work, and `README.md` for setup.
Follow the current module instructions when an older implementation differs. Identify the specific
test or visible behavior that will verify the change and state it before editing.

| Task | Start here | What to follow |
| --- | --- | --- |
| List with permissions and an editor | `src/features/access-tokens/access-tokens-page.tsx` | Read vs manage access, filters, table, right-side sheet and confirmation |
| Environment list with details | `src/features/segments/index/segments-page.tsx` and `src/features/segments/details/segment-details-page.tsx` | List URL, resource scope, tabs, required comments and cache updates |
| Create and edit forms | `src/features/expt-metrics/components/metric-sheet.tsx` | Defaults, immutable keys, distinct payloads and discard handling |
| Multi-step changes | `src/features/flags/details/flag-details-page.tsx` | Per-tab drafts, review, revisions, scheduling and change requests |
| Settings | `src/features/organization/general/general-page.tsx` | Shared tab layout, sections and per-action permissions |
| Load more | `src/features/audit-logs/iam-audit-logs-page.tsx` | Organization changes, URL filters, infinite queries and retry |

## File layout and ownership

- Use React 19 and strict TypeScript in the Vite SPA. `src/app/app.tsx` owns the theme, QueryClient,
  BrowserRouter, i18n initialization and Sonner toaster. Keep these providers at the app level.
- Work in `src/features/<feature>/`. For a single page, group `*-page.tsx`, `*-api.ts`, `*-types.ts`,
  `*-permissions.ts` and `components/` as needed. Flags and Segments split `index/` and `details/`, with
  shared files at the feature root and tab-specific code under `details/`.
- Let the page or feature hook coordinate route state, page queries and open editors. A self-contained
  feature dialog can own its operation. Pass typed data, pending state, permissions and callbacks to
  presentation components. Keep pure transforms and comparisons in adjacent `.ts` files with their tests.
- Match the local names. Use kebab-case files (`segment-sheet.tsx`, `segments-api.ts`), named PascalCase
  component exports, camelCase functions, `useXxx` hooks and explicit type imports. Prefer `@/` for
  imports across features and relative paths for siblings. Follow `.prettierrc` (two spaces, double
  quotes, no semicolons, Tailwind sorting). Limit formatting to touched files.

## Sharing components and logic

**Would a fix to this behavior belong in every caller?** If so, share that behavior in the
narrowest place that owns it. If two screens only look alike, compose the same shadcn primitives
and let each screen keep its own workflow.

Before adding a file, search for what the UI does and read the matching component and its callers.
For a picker, try `rg -n 'ResourcePickerDialog|SelectableCommandList|SelectedItemsField' src`.
Follow the import to its definition. A file under `index/` may also serve a details page.

| Scope | Where it belongs | Example |
| --- | --- | --- |
| Standard UI control | Use the generated shadcn primitive in `src/components/ui/` | `Button`, `Select`, `Sheet`, `Dialog` |
| One table or editor | Private function in the same file | `CreatorCell` and `RowActions` in `src/features/access-tokens/components/access-token-table.tsx` |
| Several sections of one page | That page's `components/` | Identity and Preferences share `Section` and `SectionFooter` from `src/features/organization/general/components/section-shell.tsx` |
| Several pages of one feature | The feature's `components/`, alongside the page folders | Flags list and compare share `src/features/flags/components/copy-flags-dialog.tsx` |
| Another feature displaying the same domain object | Keep the component with its domain owner | End Users imports `SegmentTypeCell` from `src/features/segments/components/segment-type-cell.tsx` |
| A workflow shared by multiple features | The feature that owns the workflow | Flags and Segments use `src/features/targeting/rule-editor.tsx` and `src/features/change-review/change-review-dialog.tsx` |
| UI that works across unrelated features | `src/components/` | `CopyField`, `ResourcePickerDialog`, `ListPaginationControls`, `UnavailablePage` |
| Shared behavior without markup | A feature helper or hook, or `src/lib/` for app-wide logic | Targeting uses `src/features/targeting/semver.ts`. Lists use `src/lib/use-list-query.ts`. |

### How the pieces fit

- **Compose a field.** `src/components/copy-field.tsx` combines the shadcn `Button` and `Tooltip`
  with a Lucide icon. It takes the value, labels and `onCopy`. Organization's `ReadonlyCodeField`
  adds a field label and translations in `src/features/organization/general/components/organization-form-fields.tsx`.
  `src/features/workspace/license/components/license-access-section.tsx` uses `CopyField` directly.
  Adjust spacing for both uses in `CopyField`. Keep Organization wording in its wrapper.
- **Share one feature operation.** `CopyFlagsDialog` owns its precheck, selection and copy mutation.
  The list lets the user pick a destination. `src/features/flags/compare/flags-compare-page.tsx`
  passes `lockedTarget`. Each page supplies `onSuccess` to refresh its own data. Keep the dialog
  independent of the route that opened it.
- **Adapt a common interaction.** `src/components/resource-picker-dialog.tsx` owns search, draft
  selection and the Apply button. Its callers adapt the selection to each feature.

  - `src/features/webhooks/components/environment-picker-dialog.tsx` returns the selected IDs.
  - `src/features/relay-proxies/components/environment-picker-dialog.tsx` returns resource objects.
  - `src/features/segments/index/components/scope-picker-dialog.tsx` uses `resource.rn` as the key,
    keeps the current environment selected via `requiredKeys` and supplies `isChildOf` for the hierarchy.

  Keep translations and payload conversion in the callers. If another environment picker needs the
  same project grouping, share the grouping helper across callers and keep the base dialog generic.

### Keep the shared code small

- Reuse an existing prop, variant or callback first. Add a wrapper when it supplies behavior,
  layout or copy. Skip wrappers that just forward the same props.
- Give each value one owner. A picker edits a draft and calls `onApply` to commit it. The caller
  handles persistence and permissions. Keep a generic control independent of the page's API.
- Pass variable content through `children` or a named prop. Flags supplies `ServingControl` as the
  `footer` of `RuleEditor`. The Segments page omits it. For different item types, follow
  `src/components/selectable-command-list.tsx` with typed `getKey`, `renderItem` and `onSelect`.
  Keep review copy and ledger adapters in the feature wrappers around `ChangeReviewDialog`.
- If a component starts branching on feature names or needs many interdependent switches, pull
  the differing pieces back into callers. Share just the list, field, hook or pure function that
  changes together. Split a large page by responsibility, keeping small related helpers together.
- When extracting, move the common implementation, migrate the affected callers and remove the
  duplicate logic in scope. Prefer the existing source folders for reuse within the SPA. Consider a
  separate package when another application also needs the same stable interface.

## Routing, context and runtime configuration

- Lazy-load a named page export in `src/routes/app-routes.tsx` with the existing
  `.then((module) => ({ default: module.SegmentsPage }))` pattern. Add authenticated pages as relative
  routes under `/:lang` and `SecureRoute`. Keep IAM children under `IamRouteGuard`. Login, workspace
  selection and onboarding have their own entry flows.
- For a sidebar destination, add its unlocalized `href`, `labelKey` and Lucide icon to `navigationGroups`
  in `src/features/layout/navigation.ts` and both labels in `src/lib/i18n/resources/layout.ts`.
  For settings tabs, use `WorkspaceLayout` with `WorkspaceTabs` or `OrganizationLayout` with
  `OrganizationTabs`. Keep the sidebar and context bar in `AuthenticatedLayout`.
- Get `lang` from React Router's `useParams()`. Use `resolveLang` and `localizedPath(lang, href)` in
  `src/features/layout/layout-context.ts`. Router links already use the configured basename. Encode
  dynamic path segments. Use `localizedProjectEnvPath` for links that open another environment.
- Use `getCurrentWorkspace()`, `getCurrentOrganization()` and `getCurrentProjectEnv()` from the same
  module. `getCurrentProjectEnv()` respects the current tab's override. Direct storage reads can target
  the wrong environment. Reuse `src/features/layout/auth-context-query.ts` for shared context queries.
- Read deployment values through `getRuntimeEnv()` in `src/lib/env/runtime-env.ts`. When adding a
  setting, align its types and defaults with `public/assets/env.js`, `public/assets/env.template.js`
  and `README.md`. Preserve subpath deployments and SaaS vs self-hosted behavior.

## API and server state

- Put typed request functions in the feature's `*-api.ts`. Verify unclear contracts against
  `../back-end/src/Api/Controllers/` and `../back-end/src/Application/`. Model paged results
  (`items`, `totalCount`), payloads and entities separately where their fields differ.
- For authenticated JSON endpoints use `fetchApi<T>(path, init)` from `src/lib/api/authenticated-api.ts`.
  It supplies the runtime API origin, bearer token, Workspace and Organization headers, credentials,
  token refresh and response unwrapping. `T` is the unwrapped data. Leave login and refresh to the
  existing auth code.
- Follow `src/features/segments/segments-api.ts` for `encodeURIComponent` on path values,
  `URLSearchParams` for filters, repeated `append` for array parameters, and JSON headers plus
  `JSON.stringify` for JSON bodies. Match the endpoint's version, scope and identifier. Flag details
  use a key and segment details use an ID.
- Use TanStack Query for server state. Include the resource, scope ID, and every input that changes
  the result in the query key. Use `enabled` to wait for required IDs, read access or the relevant
  tab or sheet to open. Keep transient selections and unsaved drafts in React state.
- Use `useMutation` for writes. On success, update the exact detail cache with `setQueryData` when the
  result is known and invalidate affected list or dependent queries. For a segment edit the detail key
  is `["segment-details", envId, segmentId]` and the list prefix is `["segments"]`. Invalidate stale
  data when the response alone cannot reconstruct it.
- Track the affected row with `isPending` and `variables`. Close the matching editor on success and
  keep failed edits recoverable. Use localized Sonner feedback. For HTTP failures, narrow to
  `ApiRequestError` before using `status`, `errors` or `data`. Map known codes to localized messages
  and keep a fallback, as in `src/features/flags/details/settings/insights-settings-section.tsx`.

## Permissions, licenses and change review

- Load policies with `useQuery(currentUserPoliciesQueryOptions(organizationId))` using
  `src/features/iam/current-user-policy-query.ts`. Reuse the feature's `*-permissions.ts` helpers
  and `src/features/iam/policy-matcher.ts` for action, wildcard, tag and deny matching. Use the exact
  API action names. `featureFlagRn` and `segmentRn` take the environment resource name (built from
  project and environment **keys**) and the resource's key and tags.
- Separate permission loading, request failure, denial and read-only access. When listing is protected,
  gate the query itself (`enabled: canList` in Access Tokens). Check write access per action and keep
  the API's denial handling. Preserve the feature's existing view, disabled or denied treatment.
- Check entitlements with `isFeatureGranted` from `src/features/workspace/license/license-utils.ts`.
  Pass `isFineGrainedAccessControlGranted(workspace?.license)` to `canUseFlagAction` or
  `canUseSegmentAction`. Reuse `src/components/license-gate-card.tsx` for gated UI. Where the sibling
  offers a management link, localize `/workspace/billing` for SaaS or `/workspace/license` for self-hosted.
- Preserve environment `requireChangeComment`, blocked actions and approval paths where applicable.
  For flag targeting and variation edits, keep drafts separate from saved query data. Submit the saved
  revision, then merge the returned revision and only the saved tab's fields with the helpers in
  `src/features/flags/details/flag-tab-state.ts`. Retain other drafts.

## Lists, filters and detail navigation

- Use `useListQuery()` and `useListSearch(searchParams, updateParams)` from `src/lib/use-list-query.ts`.
  Bind the input to `search` and `setSearch`. Use `debouncedSearch` in the request and query key.
  Restore filters from the URL on entry and refresh. Validate filter values and clear them with
  `null`. Write filter changes with `updateParams(updates, true)` to reset page and cursor together.
  Use `src/lib/list-filter-values.ts` for member and date filters.
- **Convert pagination once.** The URL and `ListPaginationControls` are one-based. The Segments page
  passes `pageIndex - 1` to `fetchSegments`. `fetchFeatureFlags` subtracts one inside
  `src/features/flags/flags-api.ts`. After removing the only row on page two or later, step back
  one page. Preserve cursor paging for End Users and `useInfiniteQuery` for load-more lists.
- Check the URL and the outgoing request separately. In `src/features/flags/index/flags-page.tsx`,
  `?status=on&page=3` maps to `isEnabled=true` and `pageIndex=2` on the API. Clearing status omits
  `isEnabled` and resets the page. Extend `src/test/e2e/list-url-state.spec.ts` to cover direct entry
  and refresh when changing filters.
- Use `ListDetailLink` or `useListNavigate` to open a detail, `DetailTabLink` or `useDetailNavigate`
  to move between tabs and `DetailBackLink` with a localized list fallback to return. See
  `src/components/list-detail-link.tsx` and `src/components/detail-back-link.tsx`. These preserve
  filters, pagination and environment context. For a new list with return navigation, extend the
  `listPath` allowlist in `src/lib/list-navigation.ts` and its tests. Never navigate to raw `returnTo`.

## Components and visual design

- Compose the existing base-nova shadcn/Base UI primitives in `src/components/ui/`. **Leave
  `src/index.css` and generated primitives untouched.** Wrap controls in feature or layout code.
  Add a missing primitive via the shadcn CLI or official source matching `components.json` and
  keep the generated file intact.
- Match controls through their existing props first. `src/components/ui/button.tsx` supplies `variant`,
  `size`, focus and disabled styles. Use `buttonVariants({ variant: "ghost", size: "sm" })` for a link
  styled like a compact action, as in `src/features/segments/index/components/segments-table.tsx`.
  Keep small spacing adjustments in the composing component.
- Use the Base UI `render` prop for composed triggers. Every Select requires
  `SelectContent > SelectGroup > SelectItem`, even for one group. Follow `OrganizationSelect` in
  `src/features/organization/general/components/organization-form-fields.tsx`.
- Match the compact desktop layout. `src/features/layout/authenticated-layout.tsx` already gives the
  scrolling content `p-5`. Standard lists such as Access Tokens offset it with `-m-5` and apply their
  own `bg-background px-8 py-6`. Follow the sibling's `text-2xl` heading, muted subtitle, single
  toolbar and bordered table. Keep status and risk near the action.
- Use semantic Tailwind tokens, shared variants, `cn` from `src/lib/utils.ts` and `lucide-react`
  icons. Preserve the same hierarchy in light and dark themes. For authentication pages follow
  `design/login-page-design.md` and `design/sso-login-page-design.md`.
- For new tables use TanStack Table with the shared `Table` primitives. Follow
  `src/features/access-tokens/components/access-token-table.tsx` for typed `ColumnDef` arrays,
  `useReactTable`, `getCoreRowModel` and `flexRender`. Keep server-paged rows intact. Show a skeleton
  while loading. Offer creation for an empty list when allowed, clearing filters for no matches and
  retry for recoverable errors. Reuse `src/components/list-pagination-controls.tsx` for numbered pages.
- Use Recharts for charts and Shiki or a lightweight `CodeBlock` for snippets. See
  `src/features/get-started/components/code-block.tsx`. Do not use G2 or Prism.

## Forms and translations

- Use React Hook Form with `z.object`, `z.infer`, `zodResolver`, explicit `defaultValues` and
  `handleSubmit`. Use `register` for native inputs and `useWatch` plus `setValue` for dependent
  controls. Use translation keys for Zod messages and render the error by the field with `t(...)`.
  Map validated values to the operation's payload. `MetricSheet` displays a read-only key on edit
  and includes it only on create.
- For generated keys use `slugify` from `src/lib/slugify.ts`. Check the feature's allowed characters
  and regeneration rules. For remote uniqueness checks, debounce and ignore stale results as in
  `src/features/segments/index/components/segment-sheet.tsx`.
- Follow the sibling's controlled right-side `Sheet` for editors, with a scrollable body and visible
  footer. Reinitialize when the target changes. Prevent duplicate saves and accidental dismissal
  while saving. Use the existing discard or destructive `AlertDialog` flow when appropriate.
- Use `useTranslation()` from `react-i18next` for visible copy, tooltips, validation and toasts. Add
  matching English and Chinese keys under `src/lib/i18n/resources/`. Preserve interpolation names and plural
  forms. Register new resource groups under both languages' `common` entries in `src/lib/i18n/i18n.ts`.
  Experiments, metrics and layers share `src/lib/i18n/resources/release-decision/index.ts`.

## Tests and done checklist

- Colocate Vitest `*.test.ts` and `*.test.tsx` files. For API tests, mock `fetchApi` and assert the
  encoded path, method and body as in `src/features/segments/segments-api.test.ts`. Cover permission
  rules and pure transformations directly.
- For page tests use Testing Library with `MemoryRouter`, a fresh QueryClient with retries disabled
  and real translations where needed. See `src/features/access-tokens/access-tokens-page.test.tsx`
  for allowed, denied, retry and Chinese states. Check new translation groups in
  `src/lib/i18n/i18n.test.ts`.
- For shared changes, check every caller and exercise each distinct behavior. Test the common rule
  once and the differences in the feature tests. Compare required comments in
  `src/features/change-review/change-review.test.tsx` with flag-specific save options in
  `src/features/flags/details/flag-change-review-dialog.test.tsx`.
- Put browser flows in `src/test/e2e/`. Reuse `src/test/e2e/helpers.ts` to set up runtime config,
  identity and context for mocked Playwright tests. Intercept fixture writes, including deletes,
  as in `src/test/e2e/detail-list-return.spec.ts`. Reserve Testcontainers for real-stack checks.

Run checks from `modules/front-end/` after `npm ci` on a fresh checkout. Choose checks that
exercise the change and substitute the affected tests for the examples below.

```bash
npm test -- src/features/access-tokens/access-tokens-page.test.tsx
npm run lint
npm run build
npm run test:e2e -- src/test/e2e/detail-list-return.spec.ts
```

`npm run build` includes type-checking. Use `npm test` for the full Vitest suite,
`npm run test:e2e:containers` for PostgreSQL, API and production UI integration, and
`npm run test:nginx` for Nginx behavior. For UI changes, verify the affected states in both themes
and languages, including refresh and return navigation where relevant. Report checks run, failures
and any unverified behavior.
