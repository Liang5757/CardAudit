# SteamCardAutoSeller

[中文](README.md) · [Windows x64 release](https://github.com/Liang5757/SteamCardAutoSeller/releases/latest) · [MIT](LICENSE)

Automatic listing and offline pricing for Steam trading cards. The legacy command `CardSeller.exe` still works and uses the same local listing log.

- **SteamCardAutoSeller.exe** is an experimental Windows x64 listing tool. It operates a signed-in Chrome inventory through Windows UI Automation, requires Simplified Chinese, a CNY wallet and a compatible chart layout. [Steam's Subscriber Agreement, section 4](https://store.steampowered.com/subscriber_agreement/#4) prohibits automated interaction. Your account could be restricted or terminated. Only `--self-test` runs the checks without browser access. Preview interacts with the page. Live mode can sell items immediately after batch confirmation. Mobile approvals remain manual. Read the [seller guide](seller/README.md) before use.
- **CardAudit.exe** is the offline .NET 8 pricing and listing reconciliation tool. It reads UTF-8 data without contacting Steam. Use `--json` for English field names and integer amounts in CNY fen.

## Price selection

Append `--price market` to list at the current lowest ask without chart access. Use `--price peak --days 7` (or simply `--days 7`) for the highest estimated median over the last seven local calendar days including today. This can be below the current ask. Choose 1–365 days and a chart covering the interval. An unreadable chart or missing samples stop the batch. Both modes require the exact final target. Omitting the option preserves the original monthly strategy.

```powershell
.\SteamCardAutoSeller.exe --preview --days 7
# Close the preview dialog before proceeding. Live mode requires confirmation.
.\SteamCardAutoSeller.exe --sell 1 --price market
```

## Quick start

Unzip the Windows release and replace `dotnet run --project src --` below with `.\CardAudit.exe`. To run from source, install the .NET 8 SDK and run these commands from the repository root.

```sh
dotnet run --project src -- plan 2026-03-31 examples/history.csv --json
dotnet run --project src -- audit examples/demo.tsv --json
dotnet run --project tests -c Release
```

- **Plan** reads [history.csv](examples/history.csv). Provide a stable key per card type, a date, a median price and today's lowest ask in yuan. Keep the ask constant per key. For each key it returns the greater of the ask and the highest observed median over the 30 calendar days ending on the supplied date. The sample yields 40, 55 and 94 fen. Dates after the cutoff fail validation. Missing coverage produces a null target.
- **Audit** reads [headerless TSV](examples/demo.tsv) with asset ID, state, card name, ask, peak, buyer price and expected net in that order. Amounts use integer fen. Tagged TSV rows add an eighth field, `market` (peak column is `-`) or `peak:N`. A [CSV template](examples/orders.csv) with Chinese headers uses yuan. Merge repeated events for a single asset within one batch. Allowed progression is `sent` → `phone` → `listed`. Only the latter two states contribute to estimates. Neither implies a sale.

Output items use one-based first-seen positions. Reports omit raw identifiers and names but retain financial amounts. Keep real data outside the repository. Exit codes are 0 for success, 1 for invalid input or I/O failure, 2 for missing history, unresolved submissions or adjustments outside 0–3 fen.

See [data formats](docs/formats.md) and [contributing](CONTRIBUTING.md). Unaffiliated with Valve.
