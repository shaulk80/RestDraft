# RestDraft: how the code is built

Status (2026-12-02): this is sections 1 to 7, 9 and 10 of the former `implementation-plan.md`, which still describe how the code is built. Section numbers are kept, so old references stay searchable; sections 8, 11 and 12 (milestones, risks, open items before M0) are in [history/implementation-plan-milestones.md](history/implementation-plan-milestones.md), and the log of what happened is in [history/implementation-progress-M0-M11.txt](history/implementation-progress-M0-M11.txt). References below to `implementation-progress.txt` mean that archived file. Based on [architecture.md](architecture.md); decisions there are treated as fixed. The current state is in [status.md](status.md), the plan in [plan.md](plan.md).

## 1. Conventions

These apply to every milestone. They come from the rules in `~/.claude/` and are restated here so the plan is self-contained.

- **One type per file.** The file name matches the type name. Inner classes are the only exception.
- **Records for data.** Domain types and DTOs are immutable records where possible. Mutable state lives only in ViewModels and in services that own it.
- **Errors as values.** Services return `Result` or `Result<T>` for expected failures (validation, not found, network, decryption failure). Exceptions are caught only at boundaries (HTTP executor, SQLite repositories, cipher), converted to a `Result`, and logged. Nothing is swallowed silently.
- **Async all the way.** All I/O is asynchronous. No `GetAwaiter().GetResult()`. Every async call takes a `CancellationToken`.
- **Dependency inversion.** Application code depends on interfaces defined in the Application layer. Infrastructure implements them. Tests use FakeItEasy fakes for those interfaces.
- **Tests.** NUnit, FakeItEasy, `Assert.That()`. Similar cases use parameterized `[TestCase]`. No tests for log messages. No reflection in tests.
- **Persistence DTOs.** Serialization attributes and storage shapes live in Infrastructure DTOs, mapped to and from domain records. The Domain project has no serialization dependency.
- **Method size.** Each method and class covers one responsibility. When a service grows a second responsibility, it is split.

## 2. Solution Structure

```
RestDraft.slnx
Directory.Build.props          (shared settings: nullable, analyzers, warnings)
Directory.Packages.props       (central package versions)
src/
  RestDraft.Domain/           (no project references)
  RestDraft.Application/      (-> Domain)
  RestDraft.Infrastructure/   (-> Application, Domain)
  RestDraft.UI/               (-> Application, Infrastructure; Avalonia executable)
tests/
  RestDraft.Domain.Tests/
  RestDraft.Application.Tests/
  RestDraft.Infrastructure.Tests/
  RestDraft.Integration.Tests/  (in-process Kestrel server, real HttpClient)
  RestDraft.UI.Tests/           (view models, Avalonia.Headless smoke tests)
scripts/
  build.ps1                    (restore, build, test with coverage, publish win-x64; linux-x64 deferred)
```

The solution uses the `.slnx` format, the default in the .NET 10 SDK.

Dependency rules:

- Domain depends on nothing.
- Application depends only on Domain.
- Infrastructure implements Application interfaces and depends on Application and Domain.
- UI is the composition root. It registers services from Application and Infrastructure and holds the Avalonia code.
- Nothing except UI references Avalonia.

Namespaces follow folders: `RestDraft.Domain.Collections`, `RestDraft.Application.Requests`, and so on.

## 3. Cross-Cutting Foundations

### 3.1 Result Types (Domain)

- `Results/Result.cs`: non-generic `Result` with `IsSuccess`, `Error`.
- ``Results/Result`1.cs``: `Result<T>` with `Value`.
- `Results/Error.cs`: `Category` (`ErrorCategory`) and `Message`. Optional `Details` string for technical context.
- `Results/ErrorCategory.cs`: `Validation`, `NotFound`, `Conflict`, `Network`, `Timeout`, `Cancelled`, `Storage`, `Security`, `Unexpected`.

### 3.2 Clock and Identifiers (Application abstractions)

- `IClock`: current UTC time. Lets tests control timestamps.
- `IIdGenerator`: new identifiers. Production uses `Guid.NewGuid()`; tests use fixed sequences.

### 3.3 Data Folder and Logging (Infrastructure)

- `DataFolderLocator`: resolves the data folder. Priority: `--data-dir` argument, then the `RESTDRAFT_DATA_DIR` environment variable, then `./data` beside the executable. Creates the folder on first run.
- `LoggingSetup`: Serilog with a rolling file sink in `data/logs/`. Exposed to the rest of the app through `Microsoft.Extensions.Logging`.

### 3.4 Composition Root (UI)

- `Program.cs` builds the host, resolves the data folder, and calls `AddApplication()` and `AddInfrastructure(options)`.
- Each project provides its own extension method (`ApplicationServiceCollectionExtensions`, `InfrastructureServiceCollectionExtensions`). The UI project registers its ViewModels and dialogs.

### 3.5 Build Configuration

- `Directory.Build.props`: `Nullable` enabled (its warnings are errors), analyzers enabled; the rules that fail the build are listed in `.editorconfig` (see "Build policy" in `CLAUDE.md`).
- `Directory.Packages.props`: all NuGet versions pinned in one place.
- Each project targets `net10.0`.

## 4. Domain Model

Grouped by folder. Every type is a separate file.

**Results**: `Result`, `Result<T>`, `Error`, `ErrorCategory` (section 3.1).

**Collections**
- `Collection`: `Id`, `Name`, `Root` (a `Folder`).
- `Folder`: `Id`, `Name`, `Folders` (child folders), `Requests` (child requests).
- `RequestDefinition`: `Id`, `Name`, `Method`, `Url`, `QueryParams`, `Headers`, `Body`, `Auth`.
- `KeyValueEntry`: `Key`, `Value`, `IsEnabled`.
- `RequestMethod`: enum (`Get`, `Post`, `Put`, `Patch`, `Delete`, `Head`, `Options`).

**Bodies**
- `BodyDefinition`: abstract base.
- `NoBody`, `RawBody` (`ContentType`, `Text`), `FormUrlEncodedBody` (`Fields`), `MultipartBody` (`Parts`).
- `MultipartPart`: `Name`, `Value` or `FilePath` (exactly one).

**Auth**
- `AuthDefinition`: abstract base.
- `NoAuth`, `BasicAuth` (`Username`, `Password`), `BearerAuth` (`Token`), `ApiKeyAuth` (`Key`, `Value`, `Location`).
- `ApiKeyLocation`: enum (`Header`, `Query`).
- Auth fields may contain `{{variables}}`, which are resolved at send time.

**Environments**
- `Environment`: `Id`, `Name`, `Variables`.
- `Variable`: `Name`, `Value`, `IsSecret`.

**Responses**
- `ResponseSnapshot`: `StatusCode`, `ReasonPhrase`, `Headers` (`KeyValueEntry`), `BodyPreview`, `BodySizeBytes`, `BodyFilePath` (nullable, set when the body was spilled to disk), `Timing`.
- `ResponseTiming`: `ConnectMs`, `TimeToFirstByteMs`, `TotalMs`. DNS timing is not recorded in v1 (see section 11).

**History**
- `HistoryEntry`: `Id`, `SentAt`, `Method`, `ResolvedUrl`, `RequestSnapshot` (a `RequestDefinition` copy), `StatusCode` (nullable), `DurationMs`, `ErrorMessage` (nullable).

**Validation**
- `RequestValidator`: checks the URL is an absolute http or https URL, method is set, header and key names are non-empty, and multipart parts have exactly one of value or file path.

## 5. Application Layer

### 5.1 Abstractions (interfaces)

- Persistence: `ICollectionRepository`, `IEnvironmentRepository`, `IHistoryRepository`, `ISettingsStore`, `IOpenTabsStore`.
- Execution: `IHttpExecutor` (sends an `OutgoingRequest`, returns `Result<ResponseSnapshot>`), `IFileReader` (reads multipart file parts).
- Security: `ISecretCipher` (encrypt, decrypt), `IKeyDeriver` (master password to key).
- Infrastructure services: `IClock`, `IIdGenerator`.

### 5.2 Request Execution

- `VariableResolver`: replaces `{{name}}` with the active environment value, then collection variables. Returns `Result<string>`. Unresolved names produce a `Validation` error that lists them. Secret variables are decrypted through `SecretService`, which fails with `Security` when locked.
- `OutgoingRequest`: record with `Method`, `Url`, `Headers`, `Content` (bytes, or a stream reference for files), and `Timeout`.
- `RequestBuilder`: converts a `RequestDefinition` to an `OutgoingRequest`. Applies query params, auth, and body. Uses `VariableResolver` and `IFileReader`.
- `RequestSender`: orchestrates one send. Validate, then build, then execute, then record history, then return the result. Records failed and cancelled attempts too.

### 5.3 Collections

- `CollectionService`: create, rename, delete, and list collections.
- `FolderService`: create, rename, and delete folders and requests. Enforces unique names among siblings.
- `CollectionTreeService`: move a folder or request to another folder, and reorder siblings. Rejects moves that would place a folder inside itself.

### 5.4 Environments, Secrets, History, Settings, Tabs

- `EnvironmentService`: CRUD for environments and variables. Tracks the active environment.
- `SecretService`: `SetUp(masterPassword)` on first run, `Unlock`, `Lock`, `Encrypt`, `Decrypt`. Holds the derived key in memory only while unlocked. Keeps the salt, iteration count, and a verifier value in settings, so a wrong password is detected without storing the password.
- `HistoryService`: record, search, restore a `RequestDefinition` from history, and apply retention.
- `RetentionPolicy`: keeps the most recent N entries and drops entries older than D days.
- `SettingsService`: reads and writes `AppSettings` (timeouts, redirects, SSL verification, proxy).
- `TabService`: open, close, and track dirty state. Writes tab drafts through `IOpenTabsStore`.

### 5.5 Body Formatting

- `IBodyFormatter` with `JsonBodyFormatter` (System.Text.Json) and `XmlBodyFormatter` (System.Xml.Linq). Return `Result<string>`. Invalid input gives a `Validation` error with the parser message.

## 6. Infrastructure Layer

- **Persistence:** `SqliteConnectionFactory` (Microsoft.Data.Sqlite), `SqliteMigrator`, `MigrationSetBuilder`, `IMigrationSource` (`SqlScriptMigrationSource` reads scripts, `CodeMigrationSource` wraps code migrations), `IMigration` (`SqlScriptMigration` applies one version's scripts; code migrations are possible but unused).
    - **Schema scripts:** `Persistence/MigrationScripts/NNNN/`, one folder per version. The folder name is a four-digit version of 1 or more. Each folder holds one or more `.sql` files, run in filename order (for example `0001_create_settings.sql`). The folder is copied to the output as `MigrationScripts/NNNN/`, with copy-if-newer.
    - **Versions:** planned versions are `0002` Collections, `0003` History, `0004` Environments, `0005` Open tabs. Gaps are allowed. Each version runs in its own transaction, with its `PRAGMA user_version` update in the same transaction. After a run the stored version is the highest applied version.
    - **Conventions, not validation:** scripts are not checked. Never edit a script that has shipped, and never add a version below the current one, because it would never run. Invalid folder names and empty folders are logged and skipped. A duplicate version or a failed script stops startup with the full exception in the error details.
- **DTOs and mappers:** `CollectionDto`, `FolderDto`, `RequestDto`, `BodyDto`, `AuthDto`, `EnvironmentDto`, `VariableDto`, `RequestSnapshotDto`. Mappers convert between DTOs and domain records, one mapper class per aggregate.
- **Repositories:** `SqliteCollectionRepository`, `SqliteEnvironmentRepository`, `SqliteHistoryRepository`, `SqliteSettingsStore`, `SqliteOpenTabsStore`. Each write runs in a transaction. Exceptions become `Storage` errors and are logged.
- **HTTP:** `RequestHttpClientFactory` builds an `HttpClient` from `AppSettings` (timeouts, redirects, SSL verification, proxy). `HttpRequestExecutor` implements `IHttpExecutor`. `ResponseBodyReader` keeps bodies up to 1 MB in memory and spills larger bodies to a temp file in the data folder. The preview is the first 1 MB of the body.
- **Security:** `AesGcmSecretCipher` (AES-256-GCM, 12-byte nonce, 16-byte tag, `System.Security.Cryptography`). `Pbkdf2KeyDeriver` (PBKDF2-HMAC-SHA256, 600,000 iterations, 16-byte salt).
- **Services:** `SystemClock`, `IdGenerator`, `LocalFileReader`.

## 7. UI Layer (Avalonia)

- **Shell:** `App`, `MainWindow` with `MainWindowViewModel`, main menu (File, Edit, View, Tools, Help), a thin top bar (environment, secrets), a thin bottom line for messages, and three resizable panels: Collections and History, request editor, Response (M7).
- **Sidebar:** `CollectionsTreeViewModel` with `CollectionNodeViewModel`, `FolderNodeViewModel`, `RequestNodeViewModel`. Drag-and-drop, context menu. `HistoryListViewModel` with `HistoryItemViewModel`.
- **Request editing:** `RequestTabViewModel`, `RequestBuilderViewModel`, `KeyValueEditorViewModel` with `KeyValueRowViewModel`, `AuthEditorViewModel`, `BodyEditorViewModel`.
- **Response:** `ResponseViewModel`, which shows status, timing, size, headers, and a body that can be pretty or raw.
- **Environments and secrets:** `EnvironmentSelectorViewModel`, `EnvironmentEditorViewModel`, `VariableRowViewModel`, `UnlockDialogViewModel`, `MasterPasswordSetupViewModel`.
- **Settings:** `SettingsViewModel` and `SettingsWindow`.
- **Editor integration:** `EditorLanguageMapper` maps body type to a language (JSON, XML, plain text). `CodeEditor` is an AvaloniaEdit editor; `SyntaxTheme` gives it the definitions in `Highlighting/*.xshd` in the colors of the theme, and only the start of a very long line is colored (`architecture.md`, Q15).
- **Services:** `IDialogService`, `IFilePickerService`, `IClipboardService`, `ErrorMessageFormatter` (turns `Error` into user text).
- **Keyboard shortcuts:** defined in `MainWindow` (Ctrl+Enter sends, Ctrl+S saves, Ctrl+Shift+S saves all, Ctrl+T opens a new tab, Ctrl+F4 closes one, Ctrl+Shift+F4 closes all, Ctrl+Tab and Ctrl+Shift+Tab switch request tabs in recently used order). The menu items call the same commands.

ViewModels contain no Avalonia types where possible, so they can be tested with plain NUnit.

## 9. Parameter Defaults (Proposed)

These values are proposed here and are easy to change in settings or code. Confirm or adjust them during review.

| Parameter | Proposed value | Source |
|---|---|---|
| Body preview limit | 1 MB | Architecture plan Q9 |
| Spill-to-disk threshold | 1 MB, same as the preview limit. Bodies up to 1 MB are kept in full; larger bodies are written to disk and the preview is their first 1 MB. Decided 2026-10-24, replacing the earlier 5 MB value. | Architecture plan Q9 (decision recorded in implementation-progress.txt) |
| History retention | 1000 entries or 30 days | Architecture plan 3.3 |
| PBKDF2 iterations | 600,000 (SHA-256) | Proposed; follows current OWASP guidance |
| AES-GCM key size | 256 bits | Proposed |
| Autosave debounce | 1 second | Proposed |
| Default request timeout | 30 seconds | Proposed |
| Default redirects | follow, up to 10 | Proposed |
| Connect timing | recorded; DNS not separated | Section 4 |

## 10. Test and Coverage Strategy

- **Unit tests** (Domain, Application, UI view models): fast, no I/O. FakeItEasy fakes for every interface.
- **Infrastructure tests:** SQLite in-memory databases for repositories. Cipher tests use fixed test vectors and random keys.
- **Integration tests:** in-process Kestrel server. These cover real HTTP behavior: redirects, timeouts, cancellation, and large bodies.
- **UI tests:** view models in plain NUnit. Avalonia.Headless (`Avalonia.Headless.NUnit`, verify the package at M0) for a small number of smoke tests.
- **Coverage target (a warning, not a gate; changed 2026-10-31):** coverlet (`coverlet.msbuild`) writes a Cobertura report per test project. After the tests, `scripts/build.ps1` reads the line coverage of `RestDraft.Domain` and `RestDraft.Application` and prints a warning (a GitHub annotation in CI) when either is below 80%. A miss never fails the build or a release; the tests themselves still must pass. Infrastructure and UI are measured and reported, without a target. Reason: coverlet sometimes collected no hits for a project in a run where every test passed (tag run 41194370206), and a measurement glitch must not block a release.
- **Portability checks:** `build.ps1` publishes win-x64 on every run. Manual smoke tests on Windows as in M0 and M8. Linux smoke tests follow section 8.1 in a later version.

