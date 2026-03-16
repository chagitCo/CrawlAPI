# Crawl System

A distributed web crawler that discovers pages starting from a seed URL, stores them in a database, and exposes job status and a page tree via a REST API. Crawling is **one message per URL**: each URL is processed by a worker independently, enabling horizontal scaling and clear progress via an atomic **PendingPages** counter.

---

## Table of Contents

- [Overview](#overview)
- [High-Level Design (HLD)](#high-level-design-hld)
- [Process Flow](#process-flow)
- [Database Schema](#database-schema)
- [Logging](#logging)
- [Configuration](#configuration)
- [Running the System](#running-the-system)

---

## Overview

| Component | Role |
|-----------|------|
| **CrawlApi** | REST API to create jobs, get job summary, get page tree, and list job history. Creates a job with `PendingPages = 1` and publishes a single `CrawlPageMessage` for the start URL. |
| **CrawlWorker** | Background service that consumes `CrawlPageMessage` from RabbitMQ. For each message it downloads the page, parses links, saves the page and links, then publishes new messages only for links that are within depth and within the job’s page cap. Decrements `PendingPages` when done; when it reaches 0, the worker that decremented it finalizes the job (Completed, progress updated). |
| **RabbitMQ** | Message broker. Queue: `crawl.jobs` (configurable). One message = one URL to crawl. Failed messages can be sent to a Dead-Letter Queue (DLQ). |
| **PostgreSQL** | Stores jobs, status history, crawled pages, and page-to-page links. Used for idempotency (already-crawled URL per job) and for the atomic `PendingPages` counter. |

**Key concepts:**

- **One message per URL** – Enables distributed workers and parallel processing.
- **PendingPages** – Atomic counter: number of URLs still in the queue or being processed. Initialized to 1 when the job is created; incremented when new links are enqueued (capped by max total pages); decremented when a worker finishes one URL. When it reaches 0, one worker marks the job Completed and updates progress.
- **Idempotency** – If a URL was already crawled for the job (e.g. duplicate link), the worker still decrements `PendingPages` but does not re-crawl.
- **Cap** – Each job is limited to a maximum number of pages (e.g. 200). `TryAddPendingPages` only adds “room” up to that cap; the worker publishes only that many new messages.

---

## High-Level Design (HLD)

```mermaid
flowchart TB
    subgraph Client
        HTTP[HTTP Client]
    end

    subgraph API["CrawlApi"]
        Controller[JobsController]
        AppSvc[CrawlJobApplicationService]
        Controller --> AppSvc
    end

    subgraph Queue["RabbitMQ"]
        Q[(crawl.jobs)]
        DLQ[(crawl.jobs.dlq)]
        Q -.->|nack/fail| DLQ
    end

    subgraph Workers["CrawlWorker (1..N)"]
        Consumer[ICrawlPageConsumer]
        Crawler[CrawlerService]
        Download[IPageDownloader]
        Parse[ILinkParser]
        Coord[ICrawlCoordinator]
        Consumer --> Crawler
        Crawler --> Download
        Crawler --> Parse
        Crawler --> Coord
    end

    subgraph Data["PostgreSQL"]
        DB[(CrawlDbContext)]
    end

    HTTP -->|POST /api/jobs, GET summary/tree/history| API
    AppSvc -->|Create job, PendingPages=1, Publish 1 message| Q
    AppSvc --> DB
    Q --> Consumer
    Crawler -->|Get job, pages, TryAddPendingPages, DecrementPendingPages, Save page+links| DB
    Crawler -->|Publish new CrawlPageMessages (only added count)| Q
```

**Sequence (simplified):**

1. **Client** → **API**: Create job (URL, MaxDepth).
2. **API**: Persist job with `PendingPages = 1`, publish one `CrawlPageMessage` (start URL, depth 0) to **RabbitMQ**.
3. **Worker**: Consume message → validate URL → idempotency check (already crawled? → decrement + maybe finalize) → download → parse → save **CrawledPage** + **PageLinks** → coordinator gets links to queue (depth + visited + cap) → **TryAddPendingPages** (capped) → publish only `added` new messages → **DecrementPendingPages** → if 0, mark job Completed and update progress.
4. **Client** → **API**: Get job summary or tree (read from **DB**).

---

## Process Flow

### Job creation (API)

1. Validate request (URL, MaxDepth 0–10).
2. Create `CrawlJob` (Pending, `PendingPages = 1`), add status entry, persist.
3. Publish one `CrawlPageMessage(JobId, Url, Depth: 0, ParentPageId: null, MaxDepth, ActivityId)` to the queue.

### Processing one URL (Worker)

1. **Validate URL** – If invalid, decrement `PendingPages` and optionally finalize (if 0); exit.
2. **Idempotency** – If this URL is already stored for this job, decrement and optionally finalize; exit.
3. **Load job** – Get job for update; if still Pending, mark Started.
4. **Download** – Fetch HTML via `IPageDownloader`. If not HTML or empty, decrement and optionally finalize; exit.
5. **Parse** – Extract links with `ILinkParser` (base URL, start host for in-domain ratio). On parse failure, decrement and optionally finalize; exit.
6. **Save** – Insert `CrawledPage` and its `PageLink` records.
7. **Links to queue** – `ICrawlCoordinator.GetLinksToQueueAsync`: depth &lt; MaxDepth, not already crawled, up to job cap → list of URLs to add.
8. **Reserve capacity** – `TryAddPendingPagesAsync(jobId, toQueue.Count, MaxPagesPerJob)` → returns how many were actually added (capped).
9. **Publish** – Send only `added` new `CrawlPageMessage`s (depth+1, current page as parent, same JobId/MaxDepth/ActivityId).
10. **Decrement** – `DecrementPendingPagesAsync` → new value.
11. **Finalize** – If new value is 0: load job, `MarkCompleted`, set progress from page count, save. Log “finalizing job”.

### PendingPages lifecycle

| Event | Effect |
|-------|--------|
| Job created | `SetPendingPages(1)` |
| Worker enqueues N new URLs | `TryAddPendingPages(N, …)` adds up to N, capped by max total pages; worker publishes only the `added` count |
| Worker finishes one URL (or skip) | `DecrementPendingPages` → when 0, that worker finalizes the job |

---

## Database Schema

![Web Crawler Database ERD](Database%20ERD.png)

The following Mermaid diagram shows the same entities and relationships in code form. All relevant tables and key columns are included.

```mermaid
erDiagram
    CrawlJobs ||--o{ CrawlJobStatusEntries : "has status history"
    CrawlJobs ||--o{ CrawledPages : "has pages"
    CrawledPages ||--o{ PageLinks : "outgoing links"

    CrawlJobs {
        uuid Id PK
        string Url "max 2048"
        int MaxDepth
        string Status "Pending, Running, Completed, Failed, Canceled"
        datetimeoffset CreatedAt
        datetimeoffset StartedAt
        datetimeoffset CompletedAt
        string FailureReason "max 2000"
        int TotalPages
        int ProcessedPages
        int PendingPages "atomic counter; 0 = job done"
    }

    CrawlJobStatusEntries {
        uuid Id PK
        uuid JobId FK
        string Status "max 32"
        datetimeoffset CreatedAt
    }

    CrawledPages {
        uuid Id PK
        uuid JobId FK
        uuid ParentPageId FK "nullable"
        string Url "max 2048"
        string NormalizedUrl "max 2048, unique per JobId"
        string Host "max 500"
        int Depth
        decimal DomainLinkRatio "18,6"
    }

    PageLinks {
        uuid Id PK
        uuid SourcePageId FK
        string TargetUrl "max 2048"
        string NormalizedTargetUrl "max 2048"
        bool IsWithinDomain
    }

    CrawlJobStatusEntries }|--|| CrawlJobs : "JobId"
    CrawledPages }|--|| CrawlJobs : "JobId"
    PageLinks }|--|| CrawledPages : "SourcePageId"
```

**Tables:**

- **CrawlJobs** – One row per crawl job. `PendingPages` is the number of URLs still to process (queue + in-flight); when it reaches 0, the job is finalized.
- **CrawlJobStatusEntries** – Status history (e.g. Pending → Running → Completed).
- **CrawledPages** – One row per URL crawled for a job. Unique on `(JobId, NormalizedUrl)` for idempotency.
- **PageLinks** – Outgoing links from each crawled page; unique on `(SourcePageId, NormalizedTargetUrl)`.

---

## Logging

Logging uses structured logging (e.g. `LogInformation("...", JobId, Url)`). An **ActivityId** (GUID) is set per API request and passed in `CrawlPageMessage` so that all work for that request can be correlated.

### Where and what

| Layer | What is logged |
|-------|----------------|
| **API** | Request start/end for Create, GetSummary, GetTree, GetHistory; validation; job created; initial message published. |
| **Middleware** | Unhandled exceptions and request errors (with ActivityId, path, status). |
| **Publisher** | Publish start/end (JobId, Url, Depth or Count). |
| **Consumer** | Consume start/end; invalid message → DLQ; handler failure (Error). |
| **Worker** | ProcessAsync start/end; invalid URL; already crawled; job not found; no HTML; parse failure; finalizing job; NewPending. |
| **CrawlCoordinator** | GetLinksToQueue start/end; depth at max; toQueue count after dedup. |
| **PageDownloader** | Download start/end; not HTML; download failure (Warning). |
| **LinkParser** | Parse start/end; link counts (total, in-domain). |
| **Repositories** | Key operations (GetById, Add, SaveChanges, SetPendingPages, TryAddPendingPages, DecrementPendingPages) with start/finish and optional Found/Added/NewPendingPages; errors (LogError). |

### ActivityId

- **API**: `ActivityIdMiddleware` generates a GUID per request, puts it in `HttpContext.Items`, adds response header `X-Activity-Id`, and sets it in log scope.
- **Create job**: The same ActivityId is sent in the first `CrawlPageMessage` and in any child messages so worker logs can be correlated with the creating request.
- **Worker**: When handling a message, the worker sets the message’s ActivityId in log scope so all logs for that message include it.

### Log levels

- **Information** – Normal flow (start/end, counts, state).
- **Warning** – Invalid URL, already crawled, job not found, no HTML, parse failure, download failure, invalid message to DLQ, repository “job not found” for counter updates.
- **Error** – Exceptions in repository, consumer handler, or API (unhandled/request error).

Configure levels in `appsettings.json` under `Logging.LogLevel` (e.g. `Default`, `Microsoft.AspNetCore`).

---

## Configuration

### Connection string

- **Key**: `ConnectionStrings:CrawlDb`
- **Example**: `Host=localhost;Database=crawl;Username=postgres;Password=postgres`
- Used by both **CrawlApi** and **CrawlWorker**.

### RabbitMQ

- **Section**: `RabbitMq`
- **Options**: `HostName`, `Port`, `UserName`, `Password`, `CrawlJobQueueName` (default `crawl.jobs`), `CrawlJobDlqName` (default `crawl.jobs.dlq`).

Example in `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "CrawlDb": "Host=localhost;Database=crawl;Username=postgres;Password=postgres"
  },
  "RabbitMq": {
    "HostName": "localhost",
    "Port": 5672,
    "UserName": "guest",
    "Password": "guest",
    "CrawlJobQueueName": "crawl.jobs",
    "CrawlJobDlqName": "crawl.jobs.dlq"
  }
}
```

---

## Running the System

### Prerequisites

- .NET 8 SDK
- PostgreSQL (for `CrawlDb`)
- RabbitMQ (for `crawl.jobs` and DLQ)

### Database

1. Create a database (e.g. `crawl`).
2. Set the connection string in `appsettings.json` (or environment) for both API and Worker.
3. Apply EF Core migrations from the **CrawlInfrastructure** project (or the startup project that references it):

   ```bash
   dotnet ef database update --project src/CrawlInfrastructure --startup-project src/CrawlApi
   ```

### Run API

```bash
cd src/CrawlApi
dotnet run
```

- Swagger UI: typically `https://localhost:7xxx/swagger`
- Health: `GET /api/health` (or the health endpoint you configured)

### Run Worker(s)

```bash
 cd src/CrawlWorker
 dotnet run
```

You can run multiple worker instances; each consumes from the same queue (competing consumers).

### Solution

To build the whole solution:

```bash
dotnet build CrawlSystem.sln
```

### Tests

Unit and integration tests are in `tests/CrawlTests`.

- **Unit tests** cover domain entities (`CrawlJob`, `CrawledPage`, `UrlInfo`), `LinkParser`, `CrawlCoordinator`, `CrawlJobApplicationService`, and `CrawlerService` (with mocks). No database or RabbitMQ required.
- **Integration tests** use `WebApplicationFactory<Program>` to run the API in-process; they expect the test host to use **SQLite** (e.g. via `appsettings.Testing.json` and environment `Testing`) and a **fake** `ICrawlPagePublisher` so PostgreSQL and RabbitMQ are not required. If the host uses Npgsql/RabbitMQ, those tests may return 500; run with Testing environment and the provided fixture so the host uses in-memory SQLite and the fake publisher.

Run all tests:

```bash
dotnet test tests/CrawlTests/CrawlTests.csproj
```

Run only unit tests:

```bash
dotnet test tests/CrawlTests/CrawlTests.csproj --filter "FullyQualifiedName~Unit"
```

---

## Summary

- **CrawlApi** creates jobs and publishes one initial `CrawlPageMessage` per job; workers process one URL per message, update the atomic `PendingPages` counter, and publish new messages only for links that are within depth and within the job’s page cap. When `PendingPages` reaches 0, a worker marks the job Completed and updates progress.
- **Database** holds jobs, status history, crawled pages, and links; the DB diagram and HLD above describe the schema and the flow of data and messages.
