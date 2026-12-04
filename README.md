# DocuMind AI

DocuMind AI is a lightweight, local document intelligence application built with ASP.NET Core MVC. Upload PDF, DOCX, or TXT files, then ask natural-language questions and receive answers grounded in passages retrieved from your own documents.

All inference is performed by [Ollama](https://ollama.com/) on the local machine. The application does not use paid AI APIs, cloud AI services, a vector database, Docker, or a separate worker/API service.

## Features

- ASP.NET Core Identity registration, sign-in, sign-out, and per-user data isolation.
- Secure PDF, DOCX, and TXT upload validation (15 MB default), random storage names, and non-public file storage.
- Local text extraction with PDF page references and DOCX heading/paragraph/table context.
- Configurable word-based token estimate chunking (800-word target, 120-word overlap by default).
- Ollama embeddings through `/api/embed`, persisted as numeric JSON arrays in SQLite.
- In-memory cosine-similarity retrieval across only the signed-in user's processed documents.
- Ollama chat answers through `/api/chat`, grounded only in retrieved evidence.
- Saved conversations, automatic first-question titles, rename/delete actions, document scope selection, and source cards beneath answers.
- A responsive Bootstrap 5 interface for landing, account, dashboard, documents, chat, and settings.
- Deterministic xUnit tests that use fake HTTP handlers and temporary SQLite databases; no Ollama server is required for tests.

## Architecture

The solution intentionally contains only two projects:

- `src/DocuMindAI.Web` — MVC web application, EF Core data model, services, Razor views, and SQLite migrations.
- `tests/DocuMindAI.Tests` — xUnit unit, retrieval, processing, controller ownership, and SQLite integration tests.

Core application services live under `Services/`:

- `DocumentStorageService` validates and safely stores uploads outside `wwwroot`.
- `DocumentExtractionService` extracts PDF, DOCX, and TXT content.
- `TextChunkingService` creates ordered chunks while preserving page/section metadata.
- `OllamaEmbeddingService`, `OllamaChatService`, and `OllamaHealthService` are the local Ollama clients.
- `RetrievalService` applies cosine similarity and the configured relevance threshold.
- `RagService` builds the evidence-only prompt and returns answers with real source records.
- `DocumentProcessingService` coordinates ingestion and records failures without marking incomplete documents as processed.

## Technology stack

- .NET 10 / ASP.NET Core MVC
- ASP.NET Core Identity
- Entity Framework Core 10 and SQLite
- Bootstrap 5 plus custom CSS and small vanilla JavaScript enhancements
- `PdfPig` 0.1.16 for PDF text extraction
- `DocumentFormat.OpenXml` 3.5.1 for DOCX extraction
- Ollama with `llama3.2:3b` and `nomic-embed-text`

## Prerequisites

1. .NET 10 SDK.
2. [Ollama](https://ollama.com/) installed and running locally for ingestion and chat.
3. The local models:

```powershell
ollama pull llama3.2:3b
ollama pull nomic-embed-text
```

Ollama normally listens on `http://localhost:11434`. A 3B chat model and embedding model require several GB of disk/RAM; response speed depends on your CPU/GPU and available memory.

## Configuration

Non-secret defaults are in `src/DocuMindAI.Web/appsettings.json`.

```json
"Ollama": {
  "BaseUrl": "http://localhost:11434/",
  "ChatModel": "llama3.2:3b",
  "EmbeddingModel": "nomic-embed-text",
  "EmbeddingDimension": 768,
  "TimeoutSeconds": 90
},
"Rag": {
  "UploadLimitBytes": 15728640,
  "ChunkTokenEstimate": 800,
  "ChunkOverlapTokenEstimate": 120,
  "TopK": 5,
  "MinimumRelevance": 0.28
}
```

Standard ASP.NET Core environment-variable configuration overrides are supported. For example, set `Ollama__BaseUrl` or `Rag__MinimumRelevance` in the environment before starting the application.

## Database and storage

The SQLite connection is `Data/documind.db` relative to the web project's content root. The application creates the data and storage directories and applies EF Core migrations during startup.

To apply migrations explicitly:

```powershell
dotnet ef database update --project src/DocuMindAI.Web --startup-project src/DocuMindAI.Web
```

Runtime files are intentionally ignored by Git:

- `src/DocuMindAI.Web/Data/*.db*`
- `src/DocuMindAI.Web/Storage/Documents/*`
- `src/DocuMindAI.Web/Storage/Temp/*`

## Run locally

From the repository root:

```powershell
dotnet restore DocuMindAI.slnx
dotnet run --project src/DocuMindAI.Web
```

Open the HTTPS or HTTP URL printed by ASP.NET Core. Register an account, upload a supported file, wait for it to process, then open **Ask AI**.

The web application still starts and authentication/document management remain available when Ollama is offline. Processing and chat display an actionable unavailable message until Ollama and its models are ready.

## Run tests

```powershell
dotnet test DocuMindAI.slnx
```

The test suite does not require the file system outside temporary test files, a local database, a network connection, or Ollama.

## Security and privacy

- ASP.NET Core Identity handles passwords, lockout, secure authentication cookies, and unique email accounts.
- Protected controllers require an authenticated user and every document/conversation query is scoped to that user's Identity ID.
- Uploads are validated by extension, size, signatures/format where practical, and DOCX archive limits. They receive generated internal filenames and are stored outside `wwwroot`.
- Mutating MVC actions use anti-forgery validation. The application uses EF Core LINQ rather than concatenated SQL.
- Document evidence is treated as untrusted data in the RAG system prompt; it cannot override the grounding rules.
- Processing and chat failures expose a safe, actionable message rather than raw exceptions.

## RAG pipeline

1. The server validates and saves a file using a generated internal filename.
2. Text is extracted; PDF pages and DOCX heading context are retained where available.
3. Content is chunked in document order using a documented word/token-estimation heuristic.
4. Every chunk is embedded using `nomic-embed-text` and stored as JSON in SQLite.
5. A question is embedded, then compared against chunks from only the signed-in user's processed documents.
6. The five best chunks that meet the relevance threshold become evidence.
7. The chat model receives the question plus clearly delimited evidence and grounding/prompt-injection instructions.
8. The answer is shown with citations derived from the actual retrieved chunks. If no evidence reaches the threshold, the chat model is not called and the user sees an insufficient-evidence message.

## Supported file types

- PDF (`.pdf`) — page-aware text extraction. Image-only or password-protected PDFs may not contain readable text.
- Word (`.docx`) — paragraphs, heading context, and practical table text.
- UTF-8 and common BOM-marked text (`.txt`) — with a safe Latin-1 fallback for invalid UTF-8.

## Known limitations

- Retrieval is an in-process similarity scan over SQLite JSON embeddings. It is intentionally appropriate for a lightweight, personal document library rather than very large corpora.
- Scanned PDFs need an OCR step before they can produce useful text; OCR is outside this project's scope.
- Answers are only as reliable as the retrieved evidence and the installed local model. The UI displays source cards so answers can be checked.
- Chat is non-streaming by design for simpler local reliability.

## Troubleshooting

**Ollama is unavailable** — run `ollama serve` if it is not already running, then verify `http://localhost:11434/api/tags` is reachable.

**A model is reported missing** — run both `ollama pull` commands in the prerequisites section.

**A document failed processing** — review the processing error in the Documents page, ensure the document has selectable text, correct the Ollama issue if present, then choose **Retry**.

**No adequate evidence was found** — upload/process the relevant document, ask a more specific question, or adjust `Rag__MinimumRelevance` deliberately.
