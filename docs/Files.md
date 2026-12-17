# Forge Files

[Handbook](README.md) · [Troubleshooting](Troubleshooting.md)

Use Ctrl+K to open each tool. For path-based actions use Folder, Open file, a dropped file or a path on line one. Put extra arguments on separate lines. Work on disposable copies first. File operations can access network shares if you give them network paths.

## Folder analysis

Choose a sample folder and run **Largest files** for the biggest 200 entries. **Directory sizes** summarises space by folder. **Verified duplicates** checks candidate content and reports matches without deleting anything. To test, make a copy of a small note under a different name and run the duplicate check. Compare two folders takes the second root on line two and reports missing or different files. Links are skipped during enumeration. Use direct paths without links or junctions for folder scans, renaming, image and PDF work, splitting and joining. Choose fewer than 100,000 files and expect permissions to affect results.

![Largest files from a synthetic three-file folder](screenshots/files.png)

For a baseline choose **Create SHA-256 manifest**, run and save the output outside the input folder. Choose **Verify SHA-256 manifest** with the same folder and the manifest path on line two. Expect a verified count or missing and changed entries. Extra files are ignored. Protect the reference manifest separately. A changed manifest cannot serve as independent proof.

## File inspector

Choose a PNG copy and run Signature. Expect PNG if the header matches. Recognised headers include JPEG, PDF, GIF, ZIP and several other common formats. A signature is only a hint about the type. Hex view displays up to 4 KiB starting at a decimal offset on line two. Use 0 for the beginning. SHA-256 returns a lowercase digest of the whole file.

## Split & join

Choose Split, provide a file and optionally enter the part size in MiB on line two. The default is 16 and the range is 1–1,024. A 3 MiB example at 1 MiB yields three numbered parts and checksums.txt inside a new `.parts` folder. For Join select that folder and run. Expect a neighbouring `.joined` file after checksum verification. Keep the original until you compare the result against a separate trusted digest. Checksums travel with the parts, so a changed part list cannot prove the original file was complete. Missing, damaged or renamed parts and existing destinations can prevent completion.

## Image tools

Run Metadata on a copy before sharing it. To create a smaller image select JPEG copy, enter the path, maximum width `1200` and quality `85` on successive lines. Expect a new `.copy.jpg` file. PNG copy writes `.copy.png`. Quality is 1–100 for JPEG. Re-encoding discards metadata and can affect orientation, colour and transparency. Inspect the result. It cannot remove details visible in pixels. Limits include 64 MiB input, 32 megapixels and single-frame conversion.

## PDF pages

For a three-page sample choose Extract pages and enter the path then `1,3` on line two. Expect a two-page `.extracted.pdf`. Merge documents takes one input per line in order and writes `.merged.pdf` beside the first. Split pages writes individual files into a new `.pages` folder. Use up to 32 files, 64 MiB combined and 500 output pages. Check page numbers starting at 1. Forms, signatures, bookmarks and other interactive features may be lost. Page extraction is not redaction.

## Batch renaming

Enter `trip-`, click Preview folder and choose a copy of a photo folder. Check that `day.jpg` becomes `trip-day.jpg`. Apply only after reviewing every pair and confirming the prompt. This changes names in place. The operation prefixes visible files in one folder, excluding hidden/system entries, links and subfolders. Do not change the folder while the operation is running. Rollback is best effort and a crash can interrupt it. Keep the generated `Forge-rename-*.json` file private. It records names. To reverse, use Preview undo with your own record and review the plan before confirming. Changed files or collisions may prevent reversal. If a partial rollback is reported, inspect the folder and record before proceeding.
