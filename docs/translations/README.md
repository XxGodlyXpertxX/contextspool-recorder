# Translation guide

The [English README](../../README.md) is authoritative. Each translation records the Git blob ID of the English README it was based on at the bottom of the page.

## Updating a translation

1. Compare the recorded blob with the current English README using `git cat-file -p <blob-id>` and `git diff`. Translate changes in context, including the numbered screenshot explanations and security and qualification disclosures.
2. Keep commands, flags, API identifiers, filenames and UI control labels unchanged. Use the same images and update the language selector on every page when adding a language.
3. Update the recorded blob ID using `git hash-object README.md` and keep the link pointing to the English README. The blob identifies the exact text even when the translation and English source share a commit. Check links from the translated directory and preview the page on GitHub.
4. For Persian and Arabic, retain the right-to-left container and the left-to-right containers around code blocks. Check mixed-direction paths and punctuation in the rendered page.
5. Refresh SOURCE-SHA256SUMS.txt for changed source files and verify the diff. Ask a fluent reviewer to review terminology and meaning where available.

## Languages

English, Persian (fa), Spanish (es), Simplified Chinese (zh-Hans), Russian (ru), Arabic (ar), German (de), French (fr), Brazilian Portuguese (pt-BR), Japanese (ja), Korean (ko) and Turkish (tr) are linked from the README language selector. Use standard BCP 47 language tags for new directories.

## Licensing

Original ContextSpool source code is licensed under Apache-2.0. Preserve third-party notices and attribution when editing documentation. Branding and screenshots remain subject to owner approval.
