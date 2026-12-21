import Markdown from "react-markdown"
import remarkBreaks from "remark-breaks"
import { cn } from "@/lib/utils"

type Props = {
  value: string
  className?: string
}

// react-markdown renders to React elements and ignores raw HTML, so the
// description cannot inject markup. Images are dropped as well: loading one
// would make every viewer's browser contact a host the author chose.
export function DescriptionPreview({ value, className }: Props) {
  return (
    <div
      className={cn(
        "space-y-3 text-sm leading-6 break-words",
        "[&_h1]:text-base [&_h1]:font-semibold [&_h2]:font-semibold [&_h3]:font-semibold [&_h4]:font-medium [&_h5]:font-medium [&_h6]:font-medium",
        "[&_ol]:list-decimal [&_ol]:space-y-1 [&_ol]:pl-5 [&_ul]:list-disc [&_ul]:space-y-1 [&_ul]:pl-5",
        "[&_a]:font-medium [&_a]:underline [&_a]:underline-offset-4",
        "[&_code]:rounded [&_code]:bg-muted [&_code]:px-1 [&_code]:py-0.5 [&_code]:font-mono [&_code]:text-xs",
        "[&_pre]:overflow-x-auto [&_pre]:rounded-lg [&_pre]:bg-muted [&_pre]:p-3 [&_pre_code]:bg-transparent [&_pre_code]:p-0",
        "[&_blockquote]:border-l-2 [&_blockquote]:pl-3 [&_blockquote]:text-muted-foreground",
        "[&_hr]:border-border",
        className
      )}
    >
      <Markdown
        remarkPlugins={[remarkBreaks]}
        disallowedElements={["img"]}
        components={{
          a: ({ href, title, children }) => (
            <a
              href={href}
              title={title}
              target="_blank"
              rel="noopener noreferrer"
            >
              {children}
            </a>
          ),
        }}
      >
        {value}
      </Markdown>
    </div>
  )
}
