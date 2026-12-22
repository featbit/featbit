import { useListQuery, useListSearch } from "@/lib/use-list-query"
import { parsePageCursor } from "./page-cursor"
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import {
  Download,
  MoreHorizontal,
  Settings,
  Trash2,
  Upload,
} from "lucide-react"
import { useEffect, useMemo, useState } from "react"
import { useTranslation } from "react-i18next"
import { useParams } from "react-router-dom"
import { toast } from "sonner"
import {
  flexRender,
  getCoreRowModel,
  useReactTable,
  type ColumnDef,
} from "@tanstack/react-table"
import {
  AlertDialog,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog"
import { Button } from "@/components/ui/button"
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu"
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table"
import { TooltipProvider } from "@/components/ui/tooltip"
import { getStoredUserProfile } from "@/features/auth/auth-api"
import {
  getCurrentProjectEnv,
  resolveLang,
} from "@/features/layout/layout-context"
import { cn } from "@/lib/utils"
import {
  deleteEndUsers,
  downloadEndUsers,
  fetchEndUserProperties,
  fetchEndUsers,
  saveJsonFile,
  uploadEndUsers,
} from "./end-users-api"
import type { EndUser, PageCursor } from "./end-users-types"
import { DetailsSheet } from "./components/details-sheet"
import { DisplayColumnsMenu } from "./components/display-columns-menu"
import { DownloadUsersDialog } from "./components/download-users-dialog"
import { EvaluateSheet } from "./components/evaluate-sheet"
import { ImportUsersDialog } from "./components/import-users-dialog"
import { PropertiesSheet } from "./components/properties-sheet"
import {
  CursorPagination,
  SearchInput,
  TableMessage,
  TableSkeleton,
  TruncatedValue,
} from "./components/shared"

type CursorState = {
  value?: PageCursor
  direction: "previous" | "next" | null
}

export function EndUsersPage() {
  const { t } = useTranslation()
  const { lang: langParam } = useParams()
  const lang = resolveLang(langParam)
  const queryClient = useQueryClient()
  const envId = getCurrentProjectEnv()?.envId ?? ""
  const { searchParams, updateParams, pageSize, setPageSize } = useListQuery()
  const { search, setSearch, debouncedSearch } = useListSearch(
    searchParams,
    updateParams
  )
  const cursor = { value: parsePageCursor(searchParams.get("cursor")) }
  const setCursor = (value: CursorState) =>
    updateParams({ cursor: value.value ? JSON.stringify(value.value) : null })
  const [selectedColumns, setSelectedColumns] = useState<string[]>([])
  const [importOpen, setImportOpen] = useState(false)
  const [importError, setImportError] = useState<string | null>(null)
  const [downloadOpen, setDownloadOpen] = useState(false)
  const [downloadLimitExceeded, setDownloadLimitExceeded] = useState(false)
  const [evaluateUser, setEvaluateUser] = useState<EndUser | null>(null)
  const [detailsUser, setDetailsUser] = useState<EndUser | null>(null)
  const [deleteTarget, setDeleteTarget] = useState<{
    envId: string
    user: EndUser
  } | null>(null)
  const [propertiesOpen, setPropertiesOpen] = useState(false)

  useEffect(() => {
    if (!envId) return
    try {
      const raw = localStorage.getItem(selectedColumnsStorageKey(envId))
      const stored = raw ? (JSON.parse(raw) as { attributes?: string[] }) : {}
      setSelectedColumns(stored.attributes ?? [])
    } catch {
      setSelectedColumns([])
    }
  }, [envId])

  const listQuery = useQuery({
    queryKey: [
      "end-users",
      envId,
      "list",
      debouncedSearch,
      pageSize,
      cursor.value ?? null,
    ],
    queryFn: () =>
      fetchEndUsers(
        envId,
        { searchText: debouncedSearch, pageSize },
        cursor.value
      ),
    enabled: Boolean(envId),
  })
  const propertiesQuery = useQuery({
    queryKey: ["end-users", envId, "properties"],
    queryFn: () => fetchEndUserProperties(envId),
    enabled: Boolean(envId),
    staleTime: 60_000,
  })

  const properties = useMemo(
    () => propertiesQuery.data ?? [],
    [propertiesQuery.data]
  )
  const propertyOptions = properties
    .filter((property) => !property.isBuiltIn)
    .map((property) => property.name)
  const propertyByName = useMemo(
    () => new Map(properties.map((property) => [property.name, property])),
    [properties]
  )
  const data = listQuery.data ?? { items: [] }

  const deleteMutation = useMutation({
    mutationFn: (target: { envId: string; user: EndUser }) =>
      deleteEndUsers(target.envId, [target.user.keyId]),
    onSuccess: async (_, target) => {
      setDeleteTarget(null)
      if (target.envId === envId && data.items.length === 1 && cursor.value) {
        setCursor({ direction: null })
      }
      toast.success(t("endUsers.operationSucceeded"))
      await queryClient.invalidateQueries({
        queryKey: ["end-users", target.envId, "list"],
      })
    },
    onError: () => toast.error(t("endUsers.operationFailed")),
  })
  const importMutation = useMutation({
    mutationFn: (file: File) => uploadEndUsers(envId, file),
    onSuccess: () => {
      setImportOpen(false)
      setImportError(null)
      setCursor({ direction: null })
      toast.success(t("endUsers.importDialog.success"))
      void queryClient.invalidateQueries({
        queryKey: ["end-users", envId, "list"],
      })
      void queryClient.invalidateQueries({
        queryKey: ["end-users", envId, "properties"],
      })
    },
    onError: () => setImportError(t("endUsers.importDialog.error")),
  })
  const downloadMutation = useMutation({
    mutationFn: () =>
      downloadEndUsers(envId, { searchText: debouncedSearch, pageSize }),
    onSuccess: (result) => {
      saveJsonFile(result, "end-users.json")
      setDownloadOpen(false)
      setDownloadLimitExceeded(false)
    },
    onError: (error) => {
      const message = error instanceof Error ? error.message : ""
      if (
        message.includes("EndUserLimitExceeded") ||
        message.includes("Unprocessable")
      ) {
        setDownloadLimitExceeded(true)
      } else {
        toast.error(t("endUsers.operationFailed"))
      }
    },
  })

  const columns = useMemo<ColumnDef<EndUser>[]>(
    () => [
      {
        accessorKey: "keyId",
        size: 200,
        header: t("endUsers.keyId"),
        cell: ({ row }) => <TruncatedValue value={row.original.keyId} mono />,
      },
      {
        accessorKey: "name",
        size: 180,
        header: t("endUsers.name"),
        cell: ({ row }) =>
          row.original.name ? (
            <TruncatedValue value={row.original.name} />
          ) : (
            <span className="text-muted-foreground">
              {t("endUsers.unnamed")}
            </span>
          ),
      },
      ...selectedColumns.map((column): ColumnDef<EndUser> => ({
        id: column,
        size: 180,
        header: column,
        cell: ({ row }) => {
          const rawValue =
            row.original.customizedProperties?.find(
              (property) => property.name === column
            )?.value ?? ""
          const definition = propertyByName.get(column)
          const description = definition?.presetValues.find(
            (preset) => preset.value === rawValue
          )?.description
          const value =
            rawValue && description ? `${description} (${rawValue})` : rawValue
          return <TruncatedValue value={value} muted={!value} />
        },
      })),
      {
        id: "actions",
        size: 240,
        header: t("endUsers.actions"),
        cell: ({ row }) => (
          <div className="flex items-center gap-1 whitespace-nowrap">
            <Button
              type="button"
              variant="ghost"
              size="sm"
              className="font-medium"
              onClick={() => setEvaluateUser(row.original)}
            >
              {t("endUsers.evaluate")}
            </Button>
            <Button
              type="button"
              variant="ghost"
              size="sm"
              className="font-medium"
              onClick={() => setDetailsUser(row.original)}
            >
              {t("endUsers.details")}
            </Button>
            <DropdownMenu>
              <DropdownMenuTrigger
                render={
                  <Button
                    type="button"
                    variant="ghost"
                    size="icon-sm"
                    aria-label={t("endUsers.moreActions")}
                  />
                }
              >
                <MoreHorizontal />
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end">
                <DropdownMenuItem
                  className="text-destructive"
                  onClick={() => setDeleteTarget({ envId, user: row.original })}
                >
                  <Trash2 />
                  {t("endUsers.delete")}
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
        ),
      },
    ],
    [envId, propertyByName, selectedColumns, t]
  )
  // TanStack Table exposes intentionally non-memoizable callbacks.
  // eslint-disable-next-line react-hooks/incompatible-library
  const table = useReactTable({
    data: data.items,
    columns,
    getCoreRowModel: getCoreRowModel(),
  })

  function changeSelectedColumns(columns: string[]) {
    setSelectedColumns(columns)
    if (envId) {
      localStorage.setItem(
        selectedColumnsStorageKey(envId),
        JSON.stringify({ attributes: columns })
      )
    }
  }

  return (
    <TooltipProvider>
      <div className="-m-5 min-h-[calc(100vh-3.5rem)] bg-background px-8 py-7">
        <header className="mb-10 space-y-1">
          <h1 className="text-2xl font-semibold tracking-normal">
            {t("endUsers.title")}
          </h1>
          <p className="text-sm text-muted-foreground">
            {t("endUsers.subtitle")}
          </p>
        </header>

        <div className="mb-5 flex flex-wrap items-center justify-between gap-4">
          <div className="flex flex-wrap items-center gap-3">
            <SearchInput
              value={search}
              placeholder={t("endUsers.search")}
              className="w-80"
              onChange={setSearch}
            />
            <DisplayColumnsMenu
              options={propertyOptions}
              selected={selectedColumns}
              loading={propertiesQuery.isLoading}
              onChange={changeSelectedColumns}
            />
          </div>
          <div className="flex items-center gap-2">
            <Button variant="outline" onClick={() => setImportOpen(true)}>
              <Upload />
              {t("endUsers.import")}
            </Button>
            <Button onClick={() => setPropertiesOpen(true)}>
              <Settings />
              {t("endUsers.properties")}
            </Button>
            <DropdownMenu>
              <DropdownMenuTrigger
                render={<Button type="button" variant="outline" size="icon" />}
              >
                <MoreHorizontal />
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end">
                <DropdownMenuItem
                  onClick={() => {
                    setDownloadLimitExceeded(false)
                    setDownloadOpen(true)
                  }}
                >
                  <Download />
                  {t("endUsers.download")}
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
        </div>

        <div className="isolate overflow-hidden rounded-md border bg-background">
          {listQuery.isError ? (
            <div className="flex items-center justify-between border-b bg-destructive/5 px-5 py-3 text-sm text-destructive">
              {t("endUsers.loadFailed")}
              <Button
                variant="outline"
                size="sm"
                onClick={() => void listQuery.refetch()}
              >
                {t("endUsers.retry")}
              </Button>
            </div>
          ) : null}
          <Table
            className="table-fixed"
            style={{ minWidth: Math.max(760, table.getTotalSize()) }}
          >
            <TableHeader>
              {table.getHeaderGroups().map((headerGroup) => (
                <TableRow key={headerGroup.id} className="hover:bg-transparent">
                  {headerGroup.headers.map((header) => {
                    const headerContent = header.column.columnDef.header
                    return (
                      <TableHead
                        key={header.id}
                        className={cn(
                          "overflow-hidden px-5 py-4 font-semibold",
                          header.column.id === "keyId" &&
                            "sticky left-0 z-20 bg-background",
                          header.column.id === "name" &&
                            "sticky left-[200px] z-20 bg-background",
                          header.column.id === "actions" &&
                            "sticky right-0 z-20 bg-background"
                        )}
                        style={{ width: header.getSize() }}
                      >
                        <div
                          className="truncate"
                          title={
                            typeof headerContent === "string"
                              ? headerContent
                              : undefined
                          }
                        >
                          {flexRender(headerContent, header.getContext())}
                        </div>
                      </TableHead>
                    )
                  })}
                </TableRow>
              ))}
            </TableHeader>
            <TableBody>
              {listQuery.isLoading ? (
                <TableSkeleton columns={columns.length} rows={pageSize} />
              ) : !data.items.length ? (
                debouncedSearch ? (
                  <TableMessage
                    columns={columns.length}
                    title={t("endUsers.emptySearch")}
                    action={
                      <Button variant="outline" onClick={() => setSearch("")}>
                        {t("endUsers.clearSearch")}
                      </Button>
                    }
                  />
                ) : (
                  <TableMessage
                    columns={columns.length}
                    title={t("endUsers.empty")}
                    action={
                      <Button
                        variant="outline"
                        onClick={() => setImportOpen(true)}
                      >
                        {t("endUsers.importUsers")}
                      </Button>
                    }
                  />
                )
              ) : (
                table.getRowModel().rows.map((row) => (
                  <TableRow
                    key={row.original.id}
                    className="group hover:bg-muted"
                  >
                    {row.getVisibleCells().map((cell) => (
                      <TableCell
                        key={cell.id}
                        className={cn(
                          "overflow-hidden px-5 py-4 align-middle transition-colors",
                          cell.column.id === "keyId" &&
                            "sticky left-0 z-10 bg-background group-hover:bg-muted",
                          cell.column.id === "name" &&
                            "sticky left-[200px] z-10 bg-background group-hover:bg-muted",
                          cell.column.id === "actions" &&
                            "sticky right-0 z-10 bg-background group-hover:bg-muted"
                        )}
                        style={{ width: cell.column.getSize() }}
                      >
                        {flexRender(
                          cell.column.columnDef.cell,
                          cell.getContext()
                        )}
                      </TableCell>
                    ))}
                  </TableRow>
                ))
              )}
            </TableBody>
          </Table>
        </div>
        <CursorPagination
          pageSize={pageSize}
          hasPrevious={Boolean(data.previousCursor)}
          hasNext={Boolean(data.nextCursor)}
          disabled={listQuery.isFetching}
          previousLabel={t("endUsers.previous")}
          nextLabel={t("endUsers.next")}
          perPageLabel={(size) => t("endUsers.perPage", { count: size })}
          onPrevious={() =>
            setCursor({
              value: data.previousCursor,
              direction: "previous",
            })
          }
          onNext={() =>
            setCursor({ value: data.nextCursor, direction: "next" })
          }
          onPageSizeChange={(size) => {
            setPageSize(size)
            setCursor({ direction: null })
          }}
        />

        <ImportUsersDialog
          open={importOpen}
          importing={importMutation.isPending}
          error={importError}
          onOpenChange={(open) => {
            setImportOpen(open)
            if (!open) setImportError(null)
          }}
          onImport={(file) => importMutation.mutate(file)}
        />
        <DownloadUsersDialog
          open={downloadOpen}
          downloading={downloadMutation.isPending}
          limitExceeded={downloadLimitExceeded}
          onOpenChange={(open) => {
            setDownloadOpen(open)
            if (!open) setDownloadLimitExceeded(false)
          }}
          onConfirm={() => downloadMutation.mutate()}
        />
        <AlertDialog
          open={deleteTarget?.envId === envId}
          onOpenChange={(open) => {
            if (!open && !deleteMutation.isPending) setDeleteTarget(null)
          }}
        >
          <AlertDialogContent>
            <AlertDialogHeader>
              <AlertDialogTitle>
                {t("endUsers.deleteDialog.title")}
              </AlertDialogTitle>
              <AlertDialogDescription>
                {t("endUsers.deleteDialog.description", {
                  keyId: deleteTarget?.user.keyId ?? "",
                })}
              </AlertDialogDescription>
            </AlertDialogHeader>
            <AlertDialogFooter className="border-t-0 bg-transparent">
              <Button
                variant="outline"
                disabled={deleteMutation.isPending}
                onClick={() => setDeleteTarget(null)}
              >
                {t("endUsers.deleteDialog.cancel")}
              </Button>
              <Button
                variant="destructive"
                disabled={deleteMutation.isPending}
                onClick={() =>
                  deleteTarget && deleteMutation.mutate(deleteTarget)
                }
              >
                {t(
                  deleteMutation.isPending
                    ? "endUsers.deleteDialog.deleting"
                    : "endUsers.delete"
                )}
              </Button>
            </AlertDialogFooter>
          </AlertDialogContent>
        </AlertDialog>
        {evaluateUser ? (
          <EvaluateSheet
            key={evaluateUser.id}
            envId={envId}
            user={evaluateUser}
            lang={lang}
            onOpenChange={(open) => !open && setEvaluateUser(null)}
          />
        ) : null}
        {detailsUser ? (
          <DetailsSheet
            key={detailsUser.id}
            user={detailsUser}
            onOpenChange={(open) => !open && setDetailsUser(null)}
          />
        ) : null}
        {propertiesOpen ? (
          <PropertiesSheet
            envId={envId}
            open
            properties={properties}
            loading={propertiesQuery.isLoading}
            error={propertiesQuery.isError}
            onRetry={() => void propertiesQuery.refetch()}
            onOpenChange={setPropertiesOpen}
          />
        ) : null}
      </div>
    </TooltipProvider>
  )
}

function selectedColumnsStorageKey(envId: string) {
  const profileId = getStoredUserProfile().id
  return `current-user-search-filter-attribute${profileId ? `_${profileId}` : ""}_${envId}`
}
