# Altorney Trade Enrichment Service

## How to run

```bash
dotnet run --project src/Altorney.Api
```

The API will be available at `https://localhost:7270`.

---

## API

### 1. Upload product catalogue

```bash
curl -X POST "https://localhost:7270/api/v1/products/upload" \
  -H "Content-Type: text/csv" \
  --data-binary "@largeSizeProduct.csv"
```

Expected CSV format:

```
productId,productName
1,Treasury Bills Domestic
2,Corporate Bonds Domestic
```

This replaces the entire in-memory product catalogue. Do this before enriching trades.

---

### 2. Enrich trades

```bash
curl -X POST "https://localhost:7270/api/v1/trades/enrich" \
  -H "Content-Type: text/csv" \
  --data-binary "@middleSizeTrade.csv" \
  -o processed.csv
```

Expected input format:

```
date,productId,currency,price
20160101,1,EUR,10.00
20160101,2,EUR,20.10
```

Response is streamed as CSV:

```
date,productName,currency,price
20160101,Treasury Bills Domestic,EUR,10.00
20160101,Corporate Bonds Domestic,EUR,20.10
20160101,Missing Product Name,EUR,35.34
```

**Validation rules:**
- Rows with a date that doesn't match `yyyyMMdd` are discarded and logged as errors.
- If a `productId` has no match in the catalogue, the row is kept and `productName` is set to `Missing Product Name`.
- Malformed rows (wrong column count, non-integer productId) are skipped and logged.

---

## Concurrency behaviour

The product catalogue is held in memory and protected by a `ReaderWriterLockSlim`. A few things worth knowing:

- Enrichment reads a snapshot of the catalogue at the start of the request. A product upload that arrives mid-enrichment won't affect rows already being processed.
- If a product upload starts while an enrichment is in progress, the upload cancels the enrichment's linked `CancellationToken`. The enrichment will abort cleanly and return a 500. The client can retry once the upload is complete.
- Multiple concurrent enrichment requests are fine — they all read from the same immutable snapshot.
- The input CSV is processed with one producer and `N` consumer workers (`N = Environment.ProcessorCount`), connected via a bounded channel with a capacity of 10,000 rows. This keeps memory usage flat regardless of file size.

---

## Limitations

- Only CSV input/output is supported. JSON and XML were intentionally left out to keep the pipeline as lean as possible — no serialisation overhead, pure streaming from request body to response body.
- The product catalogue lives in memory. On restart it needs to be re-uploaded.
- If a product upload cancels an ongoing enrichment, the client gets a 500 and must retry. There is no queuing of enrichment requests.

