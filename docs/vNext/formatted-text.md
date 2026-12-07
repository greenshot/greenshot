# Formatted text in the editor (beta)

With **Beta tester** switched on, a text box or speech bubble can hold formatted text. Its text is written in a small part of Markdown and is
edited in the **Text** section of the Selection panel, on the right of the editor. The text on the picture changes while you type.

- Draw a new text box or speech bubble: the Text section opens with the keyboard in it.
- Double-click a text, or use **Edit text** in its context menu, to edit it again.
- Select a part of the text and use a button (or Ctrl+B, Ctrl+I, Ctrl+U) to format it. Without a selection the button puts the marks at the caret.
- Esc goes back to the picture.

Without Beta tester, texts are edited on the picture as before. A formatted text then shows its Markdown while you edit it.

## What you can write

| Write | Shows |
|---|---|
| `**bold**` or `__bold__` | **bold** |
| `*italic*` or `_italic_` | *italic* (an `_` inside a word, like `my_file_name`, stays an `_`) |
| `++underline++` | underlined |
| `~~strikeout~~` | ~~strikeout~~ |
| `` `code` `` | `code` in a monospace font |
| `# Heading`, `## Heading`, `### Heading` | a bold, bigger line |
| `- item` (or `* item`, `+ item`) at the start of a line | • item |
| `[text]{color=red}` | the text in a color: a name like `red` or `#ff8800` |
| `[text]{size=150%}` | bigger or smaller: `150%`, `+4`, `-2` or pixels like `30` |
| `[text]{font="Courier New"}` | another installed font |
| `\*` | a plain `*` (the same for the other marks) |

Attributes can be combined: `[Warning]{color=red size=150%}`. Every line break is a new line. The color, size and font of the whole text are
still those of the element (tool bar). Sizes in percent grow and shrink with the text when it is resized.

## Variables

A formatted text can hold the variables of [variables.md](variables.md), e.g. `**${payload.title}**` or
`Taken ${payload.time:g} by ${user.username}`. They are filled in with the values of the capture every time the text is drawn, so
`${time.now}` shows the time of the last drawing (and an export the time of the export). A value shows as it is: a `*` in a window
title doesn't start italic. The `${ }` button lists the values and functions. While a `${...}` has a problem, the Text section shows
it in red and the text is drawn as it is typed. `$${` writes a `${` as it is.

## Files

The Markdown is stored in the text of the element (with its `${...}`, not their values), and the `.greenshot` file marks the text as Markdown. Greenshot 1.3 opens these files and
shows the Markdown as it is. Texts from 1.3 files are plain text; they become Markdown when they are changed in the Text section, their
characters are kept as they are (e.g. a `*` becomes `\*`).

Formatted text is drawn with ImageSharp, like for HDR images: letters can look a little different from a plain text next to them.
