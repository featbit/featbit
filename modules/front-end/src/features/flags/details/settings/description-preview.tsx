import DOMPurify from "dompurify"
import { Marked } from "marked"
import { useMemo } from "react"
import { cn } from "@/lib/utils"

type Props = {
  value: string
  className?: string
}

// GitHub-flavoured Markdown as in GitHub comments: tables, task lists,
// strikethrough, autolinks, and a single newline as a line break.
const markdown = new Marked({ gfm: true, breaks: true, async: false })

// The description is written by one user and read by others, so the HTML is
// sanitized against an allowlist: what Markdown produces plus the few inline
// HTML tags GitHub also accepts. Images are left out on purpose, because
// loading one would make every viewer's browser contact a host the author
// chose. No class or style attributes, so a description cannot restyle the
// page.
const purify = DOMPurify(window)
const sanitizeOptions = {
  ALLOWED_TAGS: [
    "a",
    "b",
    "blockquote",
    "br",
    "code",
    "del",
    "details",
    "em",
    "h1",
    "h2",
    "h3",
    "h4",
    "h5",
    "h6",
    "hr",
    "i",
    "input",
    "kbd",
    "li",
    "ol",
    "p",
    "pre",
    "s",
    "strong",
    "sub",
    "summary",
    "sup",
    "table",
    "tbody",
    "td",
    "th",
    "thead",
    "tr",
    "ul",
  ],
  ALLOWED_ATTR: [
    "align",
    "checked",
    "disabled",
    "href",
    "open",
    "start",
    "title",
    "type",
  ],
  ALLOW_ARIA_ATTR: false,
  ALLOW_DATA_ATTR: false,
}

purify.addHook("afterSanitizeAttributes", (node) => {
  if (node.tagName === "A") {
    node.setAttribute("target", "_blank")
    node.setAttribute("rel", "noopener noreferrer")
  } else if (node.tagName === "INPUT") {
    // Inputs only exist as task-list checkboxes, and they are never editable.
    node.setAttribute("type", "checkbox")
    node.setAttribute("disabled", "")
  }
})

function renderMarkdown(value: string) {
  return purify.sanitize(
    markdown.parse(value, { async: false }),
    sanitizeOptions
  )
}

// GitHub's rendered-Markdown layout, expressed with the app's theme tokens so
// it follows light and dark mode.
const previewClasses = cn(
  "space-y-3 text-sm leading-6 break-words",
  "[&>:is(h1,h2,h3,h4,h5,h6):not(:first-child)]:mt-6",
  "[&_h1]:border-b [&_h1]:pb-1.5 [&_h1]:text-xl [&_h1]:font-semibold",
  "[&_h2]:border-b [&_h2]:pb-1.5 [&_h2]:text-lg [&_h2]:font-semibold",
  "[&_h3]:text-base [&_h3]:font-semibold [&_h4]:font-semibold [&_h5]:font-semibold [&_h6]:font-semibold [&_h6]:text-muted-foreground",
  "[&_li+li]:mt-1 [&_li>ol]:mt-1 [&_li>ul]:mt-1 [&_ol]:list-decimal [&_ol]:pl-6 [&_ul]:list-disc [&_ul]:pl-6",
  "[&_li:has(>input)]:list-none [&_li>input]:mr-1.5 [&_li>input]:-ml-5 [&_li>input]:align-middle",
  "[&_a]:font-medium [&_a]:underline [&_a]:underline-offset-4",
  "[&_code]:rounded [&_code]:bg-muted [&_code]:px-1 [&_code]:py-0.5 [&_code]:font-mono [&_code]:text-xs",
  "[&_pre]:overflow-x-auto [&_pre]:rounded-lg [&_pre]:bg-muted [&_pre]:p-3 [&_pre]:leading-5 [&_pre_code]:bg-transparent [&_pre_code]:p-0",
  "[&_blockquote]:border-l-4 [&_blockquote]:pl-3 [&_blockquote]:text-muted-foreground",
  "[&_hr]:border-border",
  "[&_table]:block [&_table]:w-max [&_table]:max-w-full [&_table]:overflow-x-auto",
  "[&_tbody_tr:nth-child(2n)]:bg-muted/30 [&_td]:border [&_td]:px-3 [&_td]:py-1.5 [&_th]:border [&_th]:bg-muted/50 [&_th]:px-3 [&_th]:py-1.5 [&_th]:font-semibold",
  "[&_[align=center]]:text-center [&_[align=left]]:text-left [&_[align=right]]:text-right",
  "[&_kbd]:rounded [&_kbd]:border [&_kbd]:bg-muted [&_kbd]:px-1 [&_kbd]:font-mono [&_kbd]:text-xs",
  "[&_summary]:cursor-pointer"
)

export function DescriptionPreview({ value, className }: Props) {
  const html = useMemo(() => renderMarkdown(value), [value])
  return (
    <div
      className={cn(previewClasses, className)}
      dangerouslySetInnerHTML={{ __html: html }}
    />
  )
}
