import { RefreshCw, TriangleAlert } from "lucide-react"
import type { ReactNode } from "react"
import { ErrorBoundary } from "react-error-boundary"
import { useTranslation } from "react-i18next"
import { useLocation } from "react-router-dom"
import { Button } from "@/components/ui/button"
import { cn } from "@/lib/utils"

type Props = {
  children: ReactNode
  className?: string
}

// Shows a reload prompt instead of a blank page when rendering fails, most
// often because a lazily loaded page could not be downloaded. Moving to
// another page clears it.
export function AppErrorBoundary({ children, className }: Props) {
  const { pathname } = useLocation()

  return (
    <ErrorBoundary
      resetKeys={[pathname]}
      fallback={<ErrorFallback className={className} />}
    >
      {children}
    </ErrorBoundary>
  )
}

function ErrorFallback({ className }: { className?: string }) {
  const { t } = useTranslation()

  return (
    <div
      role="alert"
      className={cn(
        "flex min-h-[calc(100vh-7rem)] items-center justify-center px-4 py-10",
        className
      )}
    >
      <section className="flex w-full max-w-xl flex-col items-center text-center">
        <div className="flex size-16 items-center justify-center rounded-xl border bg-background text-muted-foreground shadow-sm">
          <TriangleAlert className="size-8" aria-hidden="true" />
        </div>
        <h1 className="mt-8 text-2xl font-semibold tracking-normal text-foreground">
          {t("layout.loadError.title")}
        </h1>
        <p className="mt-3 max-w-xl text-sm leading-6 text-muted-foreground">
          {t("layout.loadError.description")}
        </p>
        <Button className="mt-7" onClick={() => window.location.reload()}>
          <RefreshCw aria-hidden="true" />
          {t("layout.loadError.reload")}
        </Button>
      </section>
    </div>
  )
}
