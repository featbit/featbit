export type MarkdownAction =
  "bold" | "italic" | "heading" | "list" | "code" | "link"

export type TextSelection = {
  value: string
  selectionStart: number
  selectionEnd: number
}

const LINK_PLACEHOLDER = "url"

function wrapSelection(
  { value, selectionStart, selectionEnd }: TextSelection,
  before: string,
  after = before
): TextSelection {
  const selected = value.slice(selectionStart, selectionEnd)
  return {
    value:
      value.slice(0, selectionStart) +
      before +
      selected +
      after +
      value.slice(selectionEnd),
    selectionStart: selectionStart + before.length,
    selectionEnd: selectionEnd + before.length,
  }
}

// Adds the prefix to every selected line, or removes it when all of them
// already have it.
function toggleLinePrefix(
  { value, selectionStart, selectionEnd }: TextSelection,
  prefix: string
): TextSelection {
  const blockStart = value.lastIndexOf("\n", selectionStart - 1) + 1
  const nextBreak = value.indexOf("\n", selectionEnd)
  const blockEnd = nextBreak === -1 ? value.length : nextBreak
  const lines = value.slice(blockStart, blockEnd).split("\n")
  const remove = lines.every((line) => line.startsWith(prefix))
  const block = lines
    .map((line) => (remove ? line.slice(prefix.length) : prefix + line))
    .join("\n")

  return {
    value: value.slice(0, blockStart) + block + value.slice(blockEnd),
    selectionStart: blockStart,
    selectionEnd: blockStart + block.length,
  }
}

function insertCode(selection: TextSelection): TextSelection {
  const selected = selection.value.slice(
    selection.selectionStart,
    selection.selectionEnd
  )
  return selected.includes("\n")
    ? wrapSelection(selection, "```\n", "\n```")
    : wrapSelection(selection, "`")
}

function insertLink({
  value,
  selectionStart,
  selectionEnd,
}: TextSelection): TextSelection {
  const selected = value.slice(selectionStart, selectionEnd)
  const urlStart = selectionStart + selected.length + 3
  return {
    value:
      value.slice(0, selectionStart) +
      `[${selected}](${LINK_PLACEHOLDER})` +
      value.slice(selectionEnd),
    selectionStart: urlStart,
    selectionEnd: urlStart + LINK_PLACEHOLDER.length,
  }
}

export function applyMarkdownAction(
  action: MarkdownAction,
  selection: TextSelection
): TextSelection {
  switch (action) {
    case "bold":
      return wrapSelection(selection, "**")
    case "italic":
      return wrapSelection(selection, "_")
    case "heading":
      return toggleLinePrefix(selection, "## ")
    case "list":
      return toggleLinePrefix(selection, "- ")
    case "code":
      return insertCode(selection)
    case "link":
      return insertLink(selection)
  }
}
