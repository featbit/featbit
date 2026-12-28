import { TriangleAlert } from "lucide-react"
import { useState } from "react"
import { useTranslation } from "react-i18next"
import { CopyField } from "@/components/copy-field"
import { Alert, AlertDescription } from "@/components/ui/alert"
import { Button } from "@/components/ui/button"
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog"

export function MemberPasswordDialog({
  email,
  password,
  reset,
  onDone,
}: {
  email: string
  password: string
  reset: boolean
  onDone: () => void
}) {
  const { t } = useTranslation()
  const [copyState, setCopyState] = useState<"idle" | "copied" | "failed">(
    "idle"
  )

  async function copyPassword() {
    try {
      await navigator.clipboard.writeText(password)
      setCopyState("copied")
    } catch {
      setCopyState("failed")
    }
  }

  return (
    <Dialog open onOpenChange={() => undefined}>
      <DialogContent showCloseButton={false} className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>
            {reset ? t("iam.team.reset.success") : t("iam.team.created.title")}
          </DialogTitle>
          <DialogDescription className="break-all">{email}</DialogDescription>
        </DialogHeader>
        <Alert>
          <TriangleAlert />
          <AlertDescription>{t("iam.team.created.warning")}</AlertDescription>
        </Alert>
        <div className="space-y-2">
          <p className="text-sm font-medium">
            {reset
              ? t("iam.team.reset.password")
              : t("iam.team.created.initialPassword")}
          </p>
          <CopyField
            value={password}
            buttonLabel={
              copyState === "copied"
                ? t("iam.team.copied")
                : t("iam.team.created.copy")
            }
            tooltip={t("iam.team.created.copy")}
            className="h-10 [&_code]:select-all"
            onCopy={copyPassword}
          />
          {copyState === "failed" && (
            <p role="alert" className="text-sm text-destructive">
              {t("iam.team.created.copyFailed")}
            </p>
          )}
          <p className="text-sm text-muted-foreground">
            {t("iam.team.created.hint")}
          </p>
        </div>
        <DialogFooter>
          <Button disabled={copyState === "idle"} onClick={onDone}>
            {copyState === "failed"
              ? t("iam.team.created.saved")
              : t("iam.team.created.done")}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
