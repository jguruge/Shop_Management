# Filter price lists

`sakura-filters-2024-04-25.json` is the Sakura filter price list from Serendib International (25 April 2024,
`srs/NEW SAKURA PRICE LIST 25 APRIL 2024-1.pdf`): 535 filters with their codes, the vehicles they fit and list prices.

The API loads every `*.json` here into the `FilterCatalog` table at start-up (`DbSeeder`). Each file is loaded once
(it is recorded in `PriceListImports` as `seed:<source>`), so a restart never undoes a newer list uploaded later.

## Updating to a newer price list

Use the app: **Products → Filter finder → Update from new price list**. Upload the PDF; it is read in the background by

- the **AI agent** (Claude) when `ANTHROPIC_API_KEY` is set in `backend/.env` — reads any layout, or
- the **built-in Sakura reader** (`Features/Products/PriceLists/PriceListReaders.cs`) — no key needed, Sakura layout only.

You then review every change (prices up/down, new filters, filters no longer listed, the products of ours they affect)
and choose whether our selling prices stay, become the new list price, or move by the same percentage.

`parse_sakura_price_list.py` is the script used to build the bundled 2024 JSON from `pdftotext -layout` output; the
built-in reader is its C# equivalent and is tested against this JSON (`backend.Tests/PriceListReaderTests.cs`).
