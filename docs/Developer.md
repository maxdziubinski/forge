# Forge Developer

[Handbook](README.md) · [Gallery](Screenshots.md)

Use Ctrl+K to open each named tool in Full or Developer. For workspaces with an **Action** menu, choose the action, enter the example and press **Run**. Check the selected action each time since some choices persist.

## Structured data

To inspect a compact response select Format JSON and enter `{"ready":true,"queue":[1,2]}`. The output indents each property and array item. Minify removes formatting. Validate checks syntax. XML has separate format and validation actions. DTD processing is disabled. YAML format, validation and JSON conversion handle small single documents without tags, anchors or aliases, up to 256 Ki characters and 32 levels. Check scalar types after conversion. Format T-SQL parses and reformats SQL text without running it against a database.

![JSON formatting in the Developer module](screenshots/developer.png)

For CSV to JSON enter `name,count` then `sample,2` on the next line. Expect an array with one object and string fields. Use unique headers. JSON to CSV needs a flat array of objects with matching columns. Formula-like values can gain a leading apostrophe for spreadsheet safety. Check the result before round-tripping data.

## Regular expressions

Choose Matches or Ignore case. Place `[0-9]+` on line one and `demo 42` on line two. Expect a match for 42. The first line is the entire pattern, without slash delimiters. Patterns are limited to 2,048 characters and total input to 128 Ki characters. Matching has a 200 ms timeout. Narrow expensive expressions or reduce input if interrupted.

## Text workshop

Use Statistics on `one two` for two words and character frequencies. Unicode scalar counts can differ from UTF-16 lengths. Choose upper, lower or title case to change casing. For deduplication enter lines `b`, `a`, `b` and choose Unique lines to keep `b`, `a` in that order. Sort lines uses ordinal ordering. Filter uses a literal search on line one. Compare lines expects two documents separated by a line containing only `---` and compares corresponding lines. An inserted line can shift later differences.

## Conversions

Choose Number bases and enter `0xFF` to see decimal 255 and binary 11111111. Prefix binary with `0b`. Values are unsigned 64-bit. Reverse hex bytes turns `1234` into `3412`. Bytes to units expresses 1024 bytes as 1 KiB. Unix seconds to UTC maps 0 to the start of 1970. Use an ISO date with a time zone in the reverse direction. The remaining actions convert six-digit hex and comma-separated RGB or text and UTF-16LE hex. Use complete byte pairs.

## Test data

Enter a quantity from 1 to 1,000. Choose UUID v4 for unique test IDs, Synthetic CSV for example users or Lorem ipsum for sample prose. A quantity of 2 with Synthetic CSV produces a header and two records under example.invalid. These are samples for testing, never credentials.

## QR codes

Enter `Forge demo`, click Generate and save the PNG. Read image can recover the text from the saved file. Copy text only after inspecting it. Text input is limited to 1,500 characters and capacity depends on encoded length. Avoid secrets and treat decoded links as untrusted.

## Markdown preview

Type `# Test` followed by a blank line and `A short paragraph`. Click Preview for a heading and paragraph. This is a limited local rendering using Markdig and Windows controls. Complex blocks and inline formatting can differ from GitHub. The editor accepts 65,536 characters. Use a smaller excerpt for deeply nested documents.

## Cron schedules

Enter `*/15 * * * *` and run Next occurrences. Expect upcoming UTC times at quarter-hour boundaries. Use five fields in minute-to-weekday order. Times depend on the current clock. This previews up to ten occurrences without scheduling a task.

## Colour picker

Adjust red, green and blue sliders to 255, 128 and 0. Inspect the swatch and copy the `#FF8000` or RGB value. Values use eight bits per channel. This tool selects a colour from sliders, without sampling the desktop.
