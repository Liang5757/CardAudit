# CardAudit

[中文](README.md) · [Windows x64 release](https://github.com/Liang5757/CardAudit/releases/latest) · [MIT](LICENSE)

An offline .NET 8 command-line tool for Steam trading card pricing and listing reconciliation. Bring your own UTF-8 data. The app never signs in, contacts Steam or submits listings. The CLI prints Chinese text by default. Use `--json` for English field names and integer amounts in CNY fen.

## Quick start

Unzip the Windows release and replace `dotnet run --project src --` below with `.\CardAudit.exe`. To run from source, install the .NET 8 SDK and run these commands from the repository root.

```sh
dotnet run --project src -- plan 2026-03-31 examples/history.csv --json
dotnet run --project src -- audit examples/demo.tsv --json
dotnet run --project tests -c Release
```

- **Plan** reads [history.csv](examples/history.csv). Provide a stable key per card type, a date, a median price and today's lowest ask in yuan. Keep the ask constant per key. For each key it returns the greater of the ask and the highest observed median over the 30 calendar days ending on the supplied date. The sample yields 40, 55 and 94 fen. Dates after the cutoff fail validation. Missing coverage produces a null target.
- **Audit** reads [headerless TSV](examples/demo.tsv) with asset ID, state, card name, ask, peak, buyer price and expected net in that order. All four prices are positive integer fen. A [CSV template](examples/orders.csv) with Chinese headers uses yuan. Merge repeated events for a single asset within one batch. Allowed progression is `sent` → `phone` → `listed`. Only the latter two states contribute to estimates. Neither implies a sale.

Output items use one-based first-seen positions. Reports omit raw identifiers and names but retain financial amounts. Keep real data outside the repository. Exit codes are 0 for success, 1 for invalid input or I/O failure, 2 for missing history, unresolved submissions or adjustments outside 0–3 fen.

See [data formats](docs/formats.md) and [contributing](CONTRIBUTING.md). Unaffiliated with Valve.
