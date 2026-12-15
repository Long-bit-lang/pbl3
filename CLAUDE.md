# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Hồ Sơ Mật: a detective game for PBL3, built with WPF on .NET 8, SQL Server and EF Core 8, with LLM-driven NPCs served by Ollama by default, or Claude API as an option. Identifiers, comments, UI text and exception messages are all in Vietnamese. Keep that convention, for example `MaTaiKhoan`, `LuotChoi`, `KhoiTaoAsync`, `NghiepVuException`.

## Commands

Run these from the folder that contains `HoSoMat.sln`:

- Build: `dotnet build`
- Run the app (Windows only): `dotnet run --project HoSoMat.GUI`. Before the first run, copy `HoSoMat.GUI/appsettings.example.json` to `appsettings.json`. That file is gitignored, and its config values can be overridden with env vars prefixed `HOSOMAT_`.
- All tests: `dotnet test`. They use in-memory SQLite and fakes, so they need no SQL Server, Ollama or API key.
- Single test: `dotnet test --filter "FullyQualifiedName~GameThamVanTests"`, or for one method `--filter "FullyQualifiedName~ClassName.MethodName"`.
- SQL Server integration tests (`HoSoMat.Tests/TichHop`, `[FactSqlServer]`) are skipped unless `HOSOMAT_SQLSERVER` is set to a connection string with no `Database=` part, e.g. `Server=localhost\SQLEXPRESS;Trusted_Connection=True;TrustServerCertificate=True`. Each test creates and drops a `HoSoMat_KT_*` database.
- New migration: `dotnet tool restore` (dotnet-ef is pinned in `.config/dotnet-tools.json`), then `dotnet ef migrations add <Ten> --project HoSoMat.DAL`. The design-time factory reads `HOSOMAT_DB`, falling back to `Server=localhost`.

NuGet versions are centralized in `Directory.Packages.props`: csproj files use `<PackageReference Include="X" />` with no version. `Directory.Build.props` sets C# 12, nullable and implicit usings.

## Architecture

Layers: DTO ← DAL ← BLL ← AI ← GUI, with Tests referencing everything. Two points are not obvious:

- **Dependency inversion for AI.** BLL defines the agent interfaces in `HoSoMat.BLL/Abstractions/IAgents.cs`: `INpcAgent`, `IAssistantAgent`, `IJudgeAgent`, `ICaseWriterAgent`, `IKiemTraKetNoiAI`. `HoSoMat.AI` references BLL and implements them. BLL never references AI.
- **Win/lose and scoring are decided in C#, never by the LLM.** `HoSoMat.BLL/Services/CongThucDiem.cs` and `HoSoMat.DTO/HangSo.cs` (`LuatChoi`) hold that logic. The judge agent only grades the reasoning, on a 0–100 scale.

DI wiring: `HoSoMat.GUI/App.xaml.cs` is the composition root. It calls `AddHoSoMatDAL(conn).AddHoSoMatBLL().AddHoSoMatAI(cfg)`, each defined in an `*ServiceCollectionExtensions.cs` file in its own project, and builds with `ValidateOnBuild` and `ValidateScopes`.

- **One DI scope per logged-in user.** `PhienLamViec` (the current user) and every service that reads it (`AuthService`, `GameService`, `CaseService`, `DraftService`, `AdminService`) are Scoped; stateless services stay singletons. The desktop app opens one scope for its window; a web host must open one per user connection. Never register these as singletons or cache them in a singleton.
- **Concurrent requests are expected.** Guard read-modify-write on shared rows with a conditional `ExecuteUpdateAsync` (compare-and-set), as `LuotChoiRepository.TangSoGoiYAsync` does for hint charging, rather than load-modify-save.

### DAL

- Services use `IDbContextFactory<HoSoMatDbContext>` together with `IUnitOfWorkFactory`/`UnitOfWork`, which holds the repositories, `SaveChangesAsync` and transactions. There is no long-lived DbContext.
- `HoSoMatDbInitializer.KhoiTaoAsync` runs at startup. On SQL Server it runs `MigrateAsync`. If the DB was created from an older `database/schema.sql` that wrote no migration history, it first writes a baseline row for the first migration. On other providers, i.e. SQLite in tests, it uses `EnsureCreated` plus a portable view. It then seeds data idempotently (`Seed/DuLieuMau`).
- `database/schema.sql`, the migrations and `SqlScripts.cs` (view `vw_BangXepHang`, proc `sp_KiemTraHanMucAI`) must stay in sync. A schema change means updating all three, including a new row in the `__EFMigrationsHistory` insert at the end of `schema.sql`.
- Notebook notes (`LuotChoi.GhiChu`) and received hints (`GoiYDaNhan`) are stored per play in the DB.

### AI

- `AgentRunner` is the shared tool-calling loop for every agent. It is provider-agnostic through `ILlmClient`, with `OllamaLlmClient` over raw HttpClient and `ClaudeLlmClient` using the Anthropic SDK. It runs at most `LuatChoi.SoVongAgentToiDa` tool rounds and writes an AgentLog entry for each call.
- Tools (`HoSoMat.AI/Tools/*Tool.cs`) are created fresh for each agent run, bound to the play-session context, so they are not in DI. Schema validation is done by `JsonSchemaValidator`.
- System prompts live in `HoSoMat.AI/Prompts/*.txt` and are copied to the output folder, so they can be edited without recompiling. `PromptBuilder` assembles them.
- The provider and model for each agent come from the DB (`CauHinhAI`, edited on the admin screen), not from appsettings. The Claude key is read only from the `ANTHROPIC_API_KEY` env var.
- Daily quotas count model calls, not questions. One question can take 2–7 calls.

### GUI (MVVM with CommunityToolkit.Mvvm)

- Navigation (`HoSoMat.GUI/Services/DieuHuong.cs`) creates screen ViewModels with `ActivatorUtilities`, so they are not registered in DI. It keeps a back stack of (VM type, parameter).
- `ViewLocator` maps `ViewModels.XxxViewModel` to `Views.XxxView` by naming convention. A new screen only needs a correctly named VM/View pair.
- Business errors are thrown as `NghiepVuException`, and the global handler in `App.xaml.cs` shows the message as is. Culture is vi-VN.

### Tests

`HoSoMat.Tests/HoTroKiemThu/CsdlKiemThu.cs` seeds an in-memory SQLite template once (BCrypt is slow) and copies it for each test. Fake agents are in `HoTroKiemThu/TacNhanGia.cs`, and the AI-layer test helpers (fake LLM clients) are in `TangAI/HoTro/`. Folders: `TangDuLieu` (DAL), `TangNghiepVu` (BLL), `TangAI`, `CauHinhDI`, `TichHop`.

Default seed accounts: `nguoichoi`/`NguoiChoi@123`, `bienkich`/`BienKich@123`, `quantri`/`QuanTri@123`.
