# Final validation record

Verified 13 November 2026. This record supersedes the historical six Markdown reports in docs/, which were preserved at the student's request.

| Check | Result and evidence |
| --- | --- |
| Backend suite | 60 passed, 0 failed, 0 skipped; docs/evidence/tests-current.trx and tests-current.log |
| Test breakdown | 14 Part 2 tests; 20 earlier Part 3 topology/pipeline tests; 21 algorithm tests; 5 feedback tests. 34 + 21 + 5 = 60. |
| Fresh environment | Debian GNU/Linux 13; .NET SDK 10.0.100/runtime 10.0.0; Node 24.22.1 |
| Frontend | npm ci, lint and production build passed; frontend-*-current.log |
| HTTP | 12 grouped checks passed against a clean actual API; api-smoke-current.json |
| Benchmarks | Full JSON parses; 2,000-sensor row complete; CPU and OS-visible RAM recorded; benchmark-run.log and benchmarks.json |
| Timing interpretation | Heap/graph rows are single measurements. Each AVL row averages 1,000 queries within one process invocation. No percentiles or repeat-run confidence intervals. |
| Windows | Supplied PowerShell capture shows 60 passed on runtime 10.0.12. Separate Visual Studio IDE execution not recorded. |
| Hosted CI | Supplied screenshot shows verify succeeded in 36 s for merge PR #5; all four @v6 tags independently resolved in action-versions.json. No fresh push of this revision. CI uses Node 22 versus local Node 24.22.1. |
| Docker | CLI and daemon unavailable; configuration reviewed, runtime startup not verified. Run docker compose up --build in Docker Desktop and retain the actual output/screenshot. |
| Browser | Fresh headless application captures; no page errors and no horizontal overflow at desktop and 390 px mobile; browser-current.json. Gateway explanation and history query shown. |
| Git | No .git metadata in the uploaded ZIP and no authenticated access to the private repository. Screenshot transcription is identified explicitly; original Part 2 log preserved. Export exact final history from original clone using scripts/finalize-evidence.ps1. |
| References | URLs checked by GET with redirects; three journal publisher pages blocked automated access. Those blocks are reported, not passed off as successful reading. url-checks.json and doi-metadata.json record the scope. |
| Report | Rebuilt from corrected source content, with tables, numbered figures, source lines, references, contents and disclosure annexure. The faulty PDF body was not used. |
| Video | Intentionally pending recording/upload. Root DEMO_SCRIPT.md provides the sequence. |

The benchmark host exposes AMD EPYC 9V74 80-Core Processor, 9 logical processors and about 9.73 GiB OS-visible memory. This is the verification host, not the student's HP laptop or a physical capacity guarantee.

The six docs/*.md files were kept byte-for-byte unchanged. Their older wording, counts and report path must be interpreted using this record and docs/SmartX_Final_PoE_Report.pdf. F27–F29 are omitted from the final report ledger but remain in the preserved historical Markdown.

The supplied brief contains no separate signed plagiarism-declaration form. IIE's published responsible-AI guidance requires disclosure and chat evidence. The report includes the assistance known for this revision; the student must review it, disclose any earlier uses and retain the conversation link or labelled captures before submission (IIE, 2025b).
