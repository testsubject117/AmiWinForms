# Invoice Register regression checks

This Windows-only .NET 10 console harness links the actual Invoice Register form and its existing readers. It invokes the form's data/view/CSV methods without displaying the UI, running application startup, connecting to the configured share, or writing report files. It is a test of the existing Miscellaneous-menu report, not a separate exporter.

Run synthetic checks (no business data required):

`dotnet run --project tests/InvoiceRegister.Regression/InvoiceRegister.Regression.vbproj --configuration Release`

Optionally pass three read-only paths after `--`: the accepted local `JOURNAL.CUR`, its `REALNAME.DAT`, and the original six-column Detail CSV exported by the app. These additional assertions are specific to the accepted 2021-01-01 through 2026-09-16 selection whose actual latest invoice date is 2026-08-31. They expect 145,275 journal rows and 56,219 invoice numbers.

Coverage:

- Detail, Customer Detail, By Customer, and By Year exports.
- No synthetic headings/subtotals/grand totals in CSVs.
- Separate customer identifiers and names; blank/flagged missing or conflicting mappings.
- Duplicate mappings, duplicate transactions, zero amounts, and unchanged source precision.
- CSV comma/quote/carriage-return escaping and invariant numeric fields under en-US and fr-FR cultures.
- Explicit rounding, distinct invoice counts, actual date coverage, and validation-summary disclosure.
- Date changes invalidate loaded data/export/printing; empty reports cannot export.
- Optional accepted-snapshot comparison checks every original transaction field and amount against the prior CSV, preserving every repeated occurrence.

All CSV generation during tests is in memory. Production data and existing exports remain unchanged. The real Save dialog, companion-file writing, visible layout, and print preview still require a manual check in the rebuilt application.
