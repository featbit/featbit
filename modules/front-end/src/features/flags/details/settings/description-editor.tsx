import "@github/markdown-toolbar-element"
import {
  Bold,
  Code,
  Heading2,
  Italic,
  Link,
  List,
  ListOrdered,
  ListTodo,
  Maximize2,
  Minimize2,
  Strikethrough,
  TextQuote,
  type LucideIcon,
} from "lucide-react"
import {
  Fragment,
  useEffect,
  useRef,
  useState,
  type HTMLAttributes,
} from "react"
import { useTranslation } from "react-i18next"
import { Button } from "@/components/ui/button"
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog"
import { Separator } from "@/components/ui/separator"
import { Textarea } from "@/components/ui/textarea"
import { cn } from "@/lib/utils"
import { DescriptionPreview } from "./description-preview"

type Mode = "write" | "preview"

type Props = {
  id: string
  value: string
  // The saved description. It decides the opening mode, because the draft in
  // `value` can lag behind it for one render after the flag changes.
  savedValue: string
  disabled?: boolean
  onChange: (value: string) => void
}

// <markdown-toolbar> comes from @github/markdown-toolbar-element. It applies
// the style named by a button's data-md-button to the textarea it is "for".
declare module "react" {
  // JSX element types can only be added through the JSX namespace.
  // eslint-disable-next-line @typescript-eslint/no-namespace
  namespace JSX {
    interface IntrinsicElements {
      "markdown-toolbar": HTMLAttributes<HTMLElement> & { for: string }
    }
  }
}

type ToolbarAction =
  | "heading"
  | "bold"
  | "italic"
  | "strikethrough"
  | "quote"
  | "code"
  | "link"
  | "list"
  | "orderedList"
  | "taskList"

type ToolbarButton = { action: ToolbarAction; style: string; icon: LucideIcon }

// Grouped like GitHub's comment toolbar. Each style is one the library knows.
const toolbarGroups: ToolbarButton[][] = [
  [
    { action: "heading", style: "header-2", icon: Heading2 },
    { action: "bold", style: "bold", icon: Bold },
    { action: "italic", style: "italic", icon: Italic },
    { action: "strikethrough", style: "strikethrough", icon: Strikethrough },
  ],
  [
    { action: "quote", style: "quote", icon: TextQuote },
    { action: "code", style: "code", icon: Code },
    { action: "link", style: "link", icon: Link },
  ],
  [
    { action: "list", style: "unordered-list", icon: List },
    { action: "orderedList", style: "ordered-list", icon: ListOrdered },
    { action: "taskList", style: "task-list", icon: ListTodo },
  ],
]

const labelPrefix = "featureFlags.detailsPage.settings.descriptionEditor"

// The selected Edit/View button keeps a clearly darker background, also on
// hover, in both themes.
const modeButtonClass =
  "aria-pressed:bg-foreground/10 aria-pressed:hover:bg-foreground/10"

// Opens in preview when there is a saved description to read and in write mode
// when it is empty. Remount it (with a key) to apply that default to new
// content.
export function DescriptionEditor({
  id,
  value,
  savedValue,
  disabled,
  onChange,
}: Props) {
  const { t } = useTranslation()
  const [mode, setMode] = useState<Mode>(() =>
    savedValue.trim() ? "preview" : "write"
  )
  const [expanded, setExpanded] = useState(false)

  return (
    <>
      <EditorFrame
        id={id}
        value={value}
        disabled={disabled}
        mode={mode}
        expanded={false}
        onChange={onChange}
        onModeChange={setMode}
        onExpandedChange={setExpanded}
      />
      <Dialog open={expanded} onOpenChange={setExpanded}>
        <DialogContent
          showCloseButton={false}
          className="flex h-[calc(100vh-4rem)] flex-col sm:max-w-5xl"
        >
          <DialogHeader>
            <DialogTitle>
              {t("featureFlags.detailsPage.settings.fields.description")}
            </DialogTitle>
          </DialogHeader>
          <EditorFrame
            id={`${id}-expanded`}
            value={value}
            disabled={disabled}
            mode={mode}
            expanded
            onChange={onChange}
            onModeChange={setMode}
            onExpandedChange={setExpanded}
          />
        </DialogContent>
      </Dialog>
    </>
  )
}

type FrameProps = Omit<Props, "savedValue"> & {
  mode: Mode
  expanded: boolean
  onModeChange: (mode: Mode) => void
  onExpandedChange: (expanded: boolean) => void
}

// The inline frame caps its height and scrolls; the expanded one fills the
// dialog. Both edit the same value and share the write/preview mode.
function EditorFrame({
  id,
  value,
  disabled,
  mode,
  expanded,
  onChange,
  onModeChange,
  onExpandedChange,
}: FrameProps) {
  const { t } = useTranslation()
  const textareaRef = useRef<HTMLTextAreaElement>(null)
  const latest = useRef({ value, onChange })

  useEffect(() => {
    latest.current = { value, onChange }
  })

  // The toolbar edits the textarea directly. Where the browser cannot insert
  // text as an undoable edit, it assigns the value and fires a plain "input"
  // event that React's onChange ignores, so pick that up here.
  useEffect(() => {
    const textarea = textareaRef.current
    if (!textarea) return
    const sync = () => {
      if (textarea.value !== latest.current.value)
        latest.current.onChange(textarea.value)
    }
    textarea.addEventListener("input", sync)
    return () => textarea.removeEventListener("input", sync)
  }, [])

  function showWrite() {
    onModeChange("write")
    requestAnimationFrame(() => textareaRef.current?.focus())
  }

  const expandLabel = t(`${labelPrefix}.${expanded ? "collapse" : "expand"}`)
  const ExpandIcon = expanded ? Minimize2 : Maximize2

  return (
    <div
      className={cn(
        "overflow-hidden rounded-lg border border-input focus-within:border-ring focus-within:ring-3 focus-within:ring-ring/50",
        expanded && "flex min-h-0 flex-1 flex-col"
      )}
    >
      <div className="flex flex-wrap items-center justify-between gap-x-2 gap-y-1 border-b bg-muted/40 px-2 py-1">
        <markdown-toolbar
          for={id}
          aria-label={t(`${labelPrefix}.toolbar`)}
          className="flex flex-wrap items-center gap-0.5"
        >
          {toolbarGroups.map((group, index) => (
            <Fragment key={group[0].action}>
              {index > 0 ? (
                <Separator
                  orientation="vertical"
                  className="mx-1 data-vertical:h-4 data-vertical:self-center"
                />
              ) : null}
              {group.map(({ action, style, icon: Icon }) => (
                <Button
                  key={action}
                  type="button"
                  variant="ghost"
                  size="icon-sm"
                  className="text-muted-foreground"
                  disabled={disabled || mode === "preview"}
                  data-md-button={style}
                  aria-label={t(`${labelPrefix}.${action}`)}
                  title={t(`${labelPrefix}.${action}`)}
                >
                  <Icon />
                </Button>
              ))}
            </Fragment>
          ))}
        </markdown-toolbar>
        <div className="ml-auto flex items-center gap-1">
          <div
            role="group"
            aria-label={t(`${labelPrefix}.mode`)}
            className="flex items-center gap-0.5"
          >
            <Button
              type="button"
              variant="ghost"
              size="sm"
              className={modeButtonClass}
              aria-pressed={mode === "write"}
              onClick={showWrite}
            >
              {t(`${labelPrefix}.write`)}
            </Button>
            <Button
              type="button"
              variant="ghost"
              size="sm"
              className={modeButtonClass}
              aria-pressed={mode === "preview"}
              onClick={() => onModeChange("preview")}
            >
              {t(`${labelPrefix}.preview`)}
            </Button>
          </div>
          <Button
            type="button"
            variant="ghost"
            size="icon-sm"
            className="text-muted-foreground"
            aria-label={expandLabel}
            title={expandLabel}
            onClick={() => onExpandedChange(!expanded)}
          >
            <ExpandIcon />
          </Button>
        </div>
      </div>

      {/* Kept mounted in preview so the caret, height and undo history survive. */}
      <Textarea
        ref={textareaRef}
        id={id}
        rows={6}
        value={value}
        disabled={disabled}
        hidden={mode === "preview"}
        aria-label={
          expanded
            ? t("featureFlags.detailsPage.settings.fields.description")
            : undefined
        }
        className={cn(
          "rounded-none border-0 px-3 py-3 font-mono focus-visible:ring-0",
          expanded
            ? "min-h-0 flex-1 resize-none overflow-y-auto"
            : "max-h-96 min-h-40 resize-none overflow-y-auto"
        )}
        onChange={(event) => onChange(event.target.value)}
      />
      {mode === "preview" ? (
        <div
          className={cn(
            "overflow-y-auto px-3 py-3",
            expanded ? "min-h-0 flex-1" : "max-h-96 min-h-40"
          )}
        >
          {value.trim() ? (
            <DescriptionPreview value={value} />
          ) : (
            <p className="text-sm text-muted-foreground">
              {t(`${labelPrefix}.emptyPreview`)}
            </p>
          )}
        </div>
      ) : null}

      <p className="border-t px-3 py-2 text-xs text-muted-foreground">
        {t(`${labelPrefix}.hint`)}
      </p>
    </div>
  )
}
