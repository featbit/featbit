import { useListQuery, useListSearch } from "@/lib/use-list-query"
import { Plus, Search } from "lucide-react"
import { useCallback, useMemo, useState } from "react"
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { useTranslation } from "react-i18next"
import { useParams } from "react-router-dom"
import { ListDetailLink as Link } from "@/components/list-detail-link"
import { toast } from "sonner"
import {
  getCoreRowModel,
  useReactTable,
  type ColumnDef,
} from "@tanstack/react-table"
import { Badge } from "@/components/ui/badge"
import { Button, buttonVariants } from "@/components/ui/button"
import {
  AlertDialog,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog"
import { ApiRequestError } from "@/lib/api/authenticated-api"
import { getRuntimeEnv } from "@/lib/env/runtime-env"
import { Input } from "@/components/ui/input"
import { TooltipProvider } from "@/components/ui/tooltip"
import { getStoredUserProfile } from "@/features/auth/auth-api"
import {
  getCurrentOrganization,
  localizedPath,
  resolveLang,
} from "@/features/layout/layout-context"
import { cn } from "@/lib/utils"
import { AddMemberSheet } from "./components/add-member-sheet"
import { MemberPasswordDialog } from "./components/member-password-dialog"
import {
  RemoveMemberDialog,
  type RemoveTarget,
} from "./components/remove-member-dialog"
import {
  EmailResourceCell,
  GroupsCell,
  RowActions,
  TeamTable,
} from "./components/team-table"
import { TeamPagination } from "./components/team-pagination"
import {
  memberResourceName,
  removeMemberFromOrganization,
  removeMemberFromWorkspace,
  resetMemberPassword,
  teamMembersQueryOptions,
  teamQueryKeys,
  type PagedResult,
  type TeamMember,
} from "../team-api"

export function TeamPage() {
  const { t } = useTranslation()
  const params = useParams()
  const lang = resolveLang(params.lang)
  const queryClient = useQueryClient()
  const profile = useMemo(() => getStoredUserProfile(), [])
  const organizationId = getCurrentOrganization()?.id ?? ""
  const {
    searchParams,
    updateParams,
    pageIndex,
    pageSize,
    setPageIndex,
    setPageSize,
  } = useListQuery()
  const { search, setSearch, debouncedSearch } = useListSearch(
    searchParams,
    updateParams
  )
  const [addOpen, setAddOpen] = useState(false)
  const selfHosted = getRuntimeEnv().hostingMode === "self-hosted"
  const [resetTarget, setResetTarget] = useState<TeamMember | null>(null)
  const [credentials, setCredentials] = useState<{
    email: string
    password: string
    reset: boolean
  } | null>(null)
  const [removeTarget, setRemoveTarget] = useState<RemoveTarget>(null)
  const [isRemoving, setIsRemoving] = useState(false)

  const memberParams = useMemo(
    () => ({
      searchText: debouncedSearch,
      pageIndex: pageIndex - 1,
      pageSize,
    }),
    [debouncedSearch, pageIndex, pageSize]
  )
  const membersQuery = useQuery({
    ...teamMembersQueryOptions(organizationId, memberParams),
    enabled: Boolean(organizationId),
  })
  const data = membersQuery.data ?? { totalCount: 0, items: [] }

  const copyText = useCallback(
    async (value: string) => {
      await navigator.clipboard.writeText(value)
      toast.success(t("iam.team.copied"))
    },
    [t]
  )

  const reset = useMutation({
    mutationFn: async (member: TeamMember) => {
      // Keep the password out of the mutation cache.
      const { password } = await resetMemberPassword(member.id)
      setResetTarget(null)
      setCredentials({ email: member.email, password, reset: true })
    },
    onError: (error) => {
      toast.error(
        error instanceof ApiRequestError && error.status === 403
          ? t("iam.team.reset.denied")
          : t("iam.team.operationFailed")
      )
    },
  })

  async function confirmRemove() {
    if (!removeTarget) return

    setIsRemoving(true)
    try {
      if (removeTarget.scope === "organization") {
        await removeMemberFromOrganization(removeTarget.member.id)
      } else {
        await removeMemberFromWorkspace(removeTarget.member.id)
      }
      queryClient.setQueryData<PagedResult<TeamMember>>(
        teamQueryKeys.members(organizationId, memberParams),
        (current) => ({
          totalCount: Math.max(0, (current?.totalCount ?? 0) - 1),
          items: (current?.items ?? []).filter(
            (item) => item.id !== removeTarget.member.id
          ),
        })
      )
      void queryClient.invalidateQueries({
        queryKey: teamQueryKeys.memberLists(organizationId),
      })
      toast.success(t("iam.team.operationSucceeded"))
      setRemoveTarget(null)
    } catch {
      toast.error(t("iam.team.operationFailed"))
    } finally {
      setIsRemoving(false)
    }
  }

  const columns = useMemo<ColumnDef<TeamMember>[]>(
    () => [
      {
        accessorKey: "email",
        header: t("iam.team.columns.email"),
        cell: ({ row }) => {
          const detailsPath = localizedPath(
            lang,
            `/iam/team/${encodeURIComponent(row.original.id)}/permissions`
          )

          return (
            <EmailResourceCell
              member={row.original}
              detailsPath={detailsPath}
              onCopy={() => copyText(memberResourceName(row.original))}
            />
          )
        },
      },
      {
        accessorKey: "name",
        header: t("iam.team.columns.name"),
        cell: ({ row }) => (
          <div className="flex items-center gap-2">
            <Link
              to={localizedPath(
                lang,
                `/iam/team/${encodeURIComponent(row.original.id)}/permissions`
              )}
              className={cn(
                "font-semibold text-foreground hover:underline",
                !row.original.name && "text-muted-foreground"
              )}
            >
              {row.original.name || t("iam.team.noName")}
            </Link>
            {profile.email === row.original.email && (
              <Badge variant="secondary">{t("iam.team.you")}</Badge>
            )}
          </div>
        ),
      },
      {
        id: "groups",
        header: t("iam.team.columns.groups"),
        cell: ({ row }) => <GroupsCell groups={row.original.groups ?? []} />,
      },
      {
        id: "actions",
        header: t("iam.team.columns.actions"),
        cell: ({ row }) => (
          <div className="flex items-center gap-1">
            <Link
              to={localizedPath(
                lang,
                `/iam/team/${encodeURIComponent(row.original.id)}/permissions`
              )}
              className={cn(
                buttonVariants({ variant: "ghost", size: "sm" }),
                "font-medium"
              )}
            >
              {t("iam.team.viewDetails")}
            </Link>
            {profile.email !== row.original.email && (
              <RowActions
                onResetPassword={
                  selfHosted && row.original.origin === "Local"
                    ? () => setResetTarget(row.original)
                    : undefined
                }
                onRemoveFromOrg={() =>
                  setRemoveTarget({
                    member: row.original,
                    scope: "organization",
                  })
                }
                onRemoveFromWorkspace={() =>
                  setRemoveTarget({ member: row.original, scope: "workspace" })
                }
              />
            )}
          </div>
        ),
      },
    ],
    [copyText, lang, profile.email, selfHosted, t]
  )

  const table = useReactTable({
    data: data.items,
    columns,
    getCoreRowModel: getCoreRowModel(),
    manualPagination: true,
  })

  return (
    <TooltipProvider>
      <div className="-m-5 min-h-[calc(100vh-3.5rem)] bg-background px-8 py-6">
        <header className="mb-10 space-y-1">
          <h1 className="text-2xl font-semibold tracking-normal">
            {t("iam.team.title")}
          </h1>
          <p className="text-sm text-muted-foreground">
            {t("iam.team.subtitle")}
          </p>
        </header>

        <div className="mb-5 flex items-center justify-between gap-4">
          <div className="relative w-80">
            <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" />
            <Input
              value={search}
              placeholder={t("iam.team.searchPlaceholder")}
              className="pl-9"
              onChange={(event) => setSearch(event.target.value)}
            />
          </div>
          <Button type="button" onClick={() => setAddOpen(true)}>
            <Plus className="size-4" />
            {t("iam.team.addMember")}
          </Button>
        </div>

        <div className="overflow-hidden rounded-md border bg-background">
          {membersQuery.isError ? (
            <div className="flex items-center justify-between border-b bg-destructive/5 px-5 py-3 text-sm text-destructive">
              {t("iam.team.loadFailed")}
              <Button
                variant="outline"
                size="sm"
                onClick={() => void membersQuery.refetch()}
              >
                {t("iam.team.retry")}
              </Button>
            </div>
          ) : null}
          <TeamTable
            table={table}
            columnsCount={columns.length}
            isLoading={membersQuery.isLoading}
            hasSearch={Boolean(debouncedSearch)}
            onClearSearch={() => setSearch("")}
            onAddMember={() => setAddOpen(true)}
          />
        </div>

        <TeamPagination
          pageIndex={pageIndex}
          pageSize={pageSize}
          totalCount={data.totalCount}
          onPageIndexChange={setPageIndex}
          onPageSizeChange={(nextSize) => {
            setPageSize(nextSize)
            setPageIndex(1)
          }}
        />

        {addOpen ? (
          <AddMemberSheet
            open={addOpen}
            onOpenChange={setAddOpen}
            onAdded={(email, initialPassword) => {
              setAddOpen(false)
              if (initialPassword) {
                setCredentials({
                  email,
                  password: initialPassword,
                  reset: false,
                })
              } else {
                toast.success(t("iam.team.operationSucceeded"))
              }
              void queryClient.invalidateQueries({
                queryKey: teamQueryKeys.memberLists(organizationId),
              })
            }}
          />
        ) : null}

        {resetTarget && (
          <AlertDialog
            open
            onOpenChange={(open) => {
              if (!open && !reset.isPending) setResetTarget(null)
            }}
          >
            <AlertDialogContent>
              <AlertDialogHeader>
                <AlertDialogTitle>{t("iam.team.reset.title")}</AlertDialogTitle>
                <AlertDialogDescription className="wrap-anywhere">
                  {t("iam.team.reset.description", {
                    email: resetTarget.email,
                  })}
                </AlertDialogDescription>
              </AlertDialogHeader>
              <AlertDialogFooter className="border-t-0 bg-transparent">
                <AlertDialogCancel
                  render={<Button type="button" variant="outline" />}
                  disabled={reset.isPending}
                >
                  {t("iam.team.remove.cancel")}
                </AlertDialogCancel>
                <Button
                  variant="destructive"
                  disabled={reset.isPending}
                  onClick={() => reset.mutate(resetTarget)}
                >
                  {t("iam.team.reset.action")}
                </Button>
              </AlertDialogFooter>
            </AlertDialogContent>
          </AlertDialog>
        )}

        {credentials && (
          <MemberPasswordDialog
            {...credentials}
            onDone={() => setCredentials(null)}
          />
        )}

        <RemoveMemberDialog
          target={removeTarget}
          saving={isRemoving}
          onOpenChange={(open) => {
            if (!open) setRemoveTarget(null)
          }}
          onConfirm={confirmRemove}
        />
      </div>
    </TooltipProvider>
  )
}
