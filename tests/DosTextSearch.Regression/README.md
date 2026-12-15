# DOS text-search regression checks

Dependency-free .NET 10 console harness linking the production VB search service and context renderer. It is intentionally not added to the application solution or its shipping project. No NuGet test framework or production document is bundled.

Run from the repository root:

`dotnet run --project tests/DosTextSearch.Regression/DosTextSearch.Regression.vbproj`

To additionally validate the September 9 reference-document snapshots, append `--` and the quoted path to SPECINDX.DOC. Example:

`dotnet run --project tests/DosTextSearch.Regression/DosTextSearch.Regression.vbproj -- "C:\Users\CapnKirk\source\repos\AMiDataStore\WORD\SPECINDX.DOC"`

Reference SHA-256: `780D608EB81B231DCF727835D0ACF6AA0DBF59942F259A81E69703709D67EFE6`. The optional document is read-only and must match that hash; a future source update requires deliberate snapshot review, not removing the identity check.

Coverage:
- 50-byte context on either side; 80-column rendering; CR overwrites, CRLF advances, tabs and form-feed boundaries.
- Surviving versus overwritten highlight cells; file start/end; partial ST in the PPS result.
- LF-only line labels; case-insensitive and overlapping occurrences; stop callback; no-match and empty-file cases.
- Missing-file and callback errors propagate rather than masquerading as no matches.
- Main Menu R remains on its separate physical-line search method.
- With the reference file: first eight LF labels and first three screenshot text snapshots, including visible highlight positions and the PPS blink-off phase. Expected total: 31 assertions.

The snapshots validate the ASCII, direct-video display behavior observed in TS.COM 3.10 screenshots. This does not emulate the entire DOS program, its alternative ANSI-output mode, EBCDIC/WordStar high-bit modes, or every buffer-boundary case. Actual WinForms visual/key/timer testing remains separate. The linked unchanged option-R reader may report its existing BC42030 uninitialized-ByRef warning when this standalone project compiles it.
