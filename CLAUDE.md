# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Hồ Sơ Mật: a detective game for PBL3 — a Blazor Server web app (`HoSoMat.Web`) on .NET 10, SQL Server and EF Core 10, with LLM-driven NPCs served by Ollama by default, or Claude API as an option. (A WPF desktop app, `HoSoMat.GUI`, was the original front end and was deleted once every screen had been ported to the web; the `HoSoMat.BLL`/`DAL`/`AI` layers below are shared and were designed for it, which is why they are UI-agnostic.) Identifiers, comments, UI text and exception messages are all in Vietnamese. Keep that convention, for example `MaTaiKhoan`, `LuotChoi`, `KhoiTaoAsync`, `NghiepVuException`.

## Commands

Run these from the folder that contains `HoSoMat.sln`:

- Build: `dotnet build`
- Run the app: `dotnet run --project HoSoMat.Web` (http://localhost:5080, `Development` via launchSettings). Copy `HoSoMat.Web/appsettings.example.json` to `appsettings.json` (gitignored) or set the connection string through an env var prefixed `HOSOMAT_`, e.g. `HOSOMAT_ConnectionStrings__HoSoMatDB`.
- All tests: `dotnet test`. They use in-memory SQLite and fakes, so they need no SQL Server, Ollama or API key.
- Single test: `dotnet test --filter "FullyQualifiedName~GameThamVanTests"`, or for one method `--filter "FullyQualifiedName~ClassName.MethodName"`.
- SQL Server integration tests (`HoSoMat.Tests/TichHop`, `[FactSqlServer]`) are skipped unless `HOSOMAT_SQLSERVER` is set to a connection string with no `Database=` part, e.g. `Server=localhost\SQLEXPRESS;Trusted_Connection=True;TrustServerCertificate=True`. Each test creates and drops a `HoSoMat_KT_*` database.
- New migration: `dotnet tool restore` (dotnet-ef is pinned in `.config/dotnet-tools.json`), then `dotnet ef migrations add <Ten> --project HoSoMat.DAL`. The design-time factory reads `HOSOMAT_DB`, falling back to `Server=localhost`.

NuGet versions are centralized in `Directory.Packages.props`: csproj files use `<PackageReference Include="X" />` with no version. `Directory.Build.props` sets C# 14, nullable and implicit usings.

## Architecture

Layers: DTO ← DAL ← BLL ← AI ← Web, with Tests referencing DTO, DAL, BLL, AI and Web. Two points are not obvious:

- **Dependency inversion for AI.** BLL defines the agent interfaces in `HoSoMat.BLL/Abstractions/IAgents.cs`: `INpcAgent`, `IAssistantAgent`, `IJudgeAgent`, `ICaseWriterAgent`, `IKiemTraKetNoiAI`. `HoSoMat.AI` references BLL and implements them. BLL never references AI.
- **Win/lose and scoring are decided in C#, never by the LLM.** `HoSoMat.BLL/Services/CongThucDiem.cs` and `HoSoMat.DTO/HangSo.cs` (`LuatChoi`) hold that logic. The judge agent only grades the reasoning, on a 0–100 scale. `LuatChoi` also holds the per-play caps: `SoCauHoiMoiLuotToiDa` (300 questions, checked in `GameService.GhiCauHoiAsync` before anything is saved) and `SoTinNhanHienThiToiDa` (the interrogation page loads only the newest 200 messages; there is no paging).

DI wiring: the composition root is `HoSoMat.Web/Program.cs` (the host validates the container only in Development). It calls `AddHoSoMatDAL(conn).AddHoSoMatBLL().AddHoSoMatAI(cfg)`, each defined in an `*ServiceCollectionExtensions.cs` file in its own project.

- **One DI scope per Blazor circuit / HTTP request, reused across logout/login.** `PhienLamViec` (the current user) and every service that reads it (`AuthService`, `GameService`, `CaseService`, `DraftService`, `AdminService`) are Scoped; stateless services stay singletons. Never register these as singletons or cache them in a singleton; a scoped service must not cache per-user data, or must reset it on `PhienLamViec.NguoiDungThayDoi`.
- **Concurrent requests are expected.** Guard read-modify-write on shared rows with a conditional `ExecuteUpdateAsync` (compare-and-set), as `LuotChoiRepository.TangSoGoiYAsync` does for hint charging, rather than load-modify-save.

### DAL

- BLL services take only `IUnitOfWorkFactory`/`UnitOfWork` (repositories, `SaveChangesAsync`, transactions) and must not reference EF Core types; `IDbContextFactory<HoSoMatDbContext>` is used inside the DAL and by the composition roots at startup. There is no long-lived DbContext. The one exception is catching `DbUpdateException` when a unique index rejects a racing insert: re-read the DB, return the business result, and rethrow the original save error if the re-read finds nothing or fails itself. Two places do this: `TrungTaiKhoan.LuuAsync` (duplicate user name/email) and `GameService.BatDauHoacTiepTucAsync` (`UX_LuotChoi_DangChoi`, one DangChoi play per account and case, so two tabs that press Bắt đầu together share one play).
- `HoSoMatDbInitializer.KhoiTaoAsync` runs at startup. On SQL Server it runs `MigrateAsync`. If the DB was created from an older `database/schema.sql` that wrote no migration history, it first writes a baseline row for the first migration. On other providers, i.e. SQLite in tests, it uses `EnsureCreated` plus a portable view. It then seeds data idempotently (`Seed/DuLieuMau`).
- `database/schema.sql`, the migrations and `SqlScripts.cs` (view `vw_BangXepHang`, proc `sp_KiemTraHanMucAI`) must stay in sync. A schema change means updating all three, including a new row in the `__EFMigrationsHistory` insert at the end of `schema.sql`.
- Notebook notes (`LuotChoi.GhiChu`) and received hints (`GoiYDaNhan`) are stored per play in the DB.

### AI

- `AgentRunner` is the shared tool-calling loop for every agent. It is provider-agnostic through `ILlmClient`, with `OllamaLlmClient` over raw HttpClient and `ClaudeLlmClient` using the Anthropic SDK. It runs at most `LuatChoi.SoVongAgentToiDa` tool rounds and writes an AgentLog entry for each call.
- Tools (`HoSoMat.AI/Tools/*Tool.cs`) are created fresh for each agent run, bound to the play-session context, so they are not in DI. Schema validation is done by `JsonSchemaValidator`.
- System prompts live in `HoSoMat.AI/Prompts/*.txt` and are copied to the output folder, so they can be edited without recompiling. `PromptBuilder` assembles them.
- The provider and model for each agent come from the DB (`CauHinhAI`, edited on the admin screen), not from appsettings. The Claude key is read only from the `ANTHROPIC_API_KEY` env var.
- Daily quotas count model calls, not questions. One question can take 2–7 calls.

### Web (Blazor Server, `HoSoMat.Web`)

- **Render modes** are chosen per page in `Components/App.razor` (`DuongDan.LaTrangTinh`): `/tai-khoan/*` and `/loi` render static SSR, because signing in/out writes the cookie through `HttpContext`; every other page is `InteractiveServer` with prerendering off, so a page initializes once, inside the circuit. `TaiKhoanLayout` force-reloads an account page that the interactive router opened.
- **Session.** The cookie carries the account id, the role (only for showing/hiding menus) and `DauPhien` (a hash of role + password hash). `AuthService.KhoiPhucPhienAsync` rebuilds `PhienLamViec` from the DB on every HTTP request (`XacThuc/XacThucCookie`), when a circuit opens (`Components/KhoiPhucPhien`, which holds back the Router until it is done) and every minute (`XacThuc/XacThucMach`). Changing the password or role therefore ends existing sessions; a locked account is refused while locked. The password is changed on the static page `/tai-khoan/doi-mat-khau`, which re-issues this browser's cookie with the new `DauPhien` (keeping "remember me"); the login page sends a signed-in GET straight to `ReturnUrl` (except right after registering, so the user can switch to the new account), so other tabs of the same browser come back by themselves. Logging out only deletes this browser's cookie: other open tabs keep their circuit until they reload. Display the user from `PhienLamViec`, never from claims.
- **Login lock.** The web passes the client's address (`XacThuc/NguonYeuCau`: IPv4 per address, IPv6 per /64) to `AuthService.DangNhapAsync` and `DoiMatKhauAsync`, so 5 wrong passwords (login and current password share one counter) lock only that (account, source) pair, in memory (`GioiHanDangNhap`, singleton); a stranger cannot lock someone else out. Without a source the whole account would be locked in the DB, but the web always supplies one.
- Pages call BLL services from the circuit and show `NghiepVuException.Message`. `GioiHanYeuCauAI` (singleton) allows one AI request per account at a time, across tabs.
- **Interactive pages** inherit `Components/TrangCoBan`. `ChayAsync` runs one BLL call at a time (`DangBan` disables the page's controls, `KhiRoiTrang` cancels it when the page goes away) and turns exceptions into the `Loi`/`ThongBao` lines that `Chung/ThongDiep` shows. A multi-step flow (dialog, then BLL call, then reload) runs inside `LuongAsync` (`DangXuLy` blocks a second flow while a dialog waits) and calls `ChayVaVeAsync`, which renders the busy state at once and gives keyboard focus back to the clicked button (`wwwroot/hosomat.js`). Dialogs come from the scoped `Chung/HopThoai` (`XacNhanAsync`, `ThongBaoAsync`, `LoiAsync`, `NhapChuoiAsync`), drawn by `KhungHopThoai` in the layout; a button only answers the dialog that drew it. Unsaved-change guards use `NavigationLock`. Routes are in `DuongDan.cs`. Culture is vi-VN.
- On .NET 10, `blazor.web.js` uses a `pagehide` listener (not `unload`) to tell the server that a tab closed, so a closed tab's circuit lingers for about 3 minutes. Under .NET 8 the `unload` listener made Edge log "Permissions policy violation: unload is not allowed in this document." on every full page load; that line is gone on .NET 10. Browser tests still filter exactly that line, which is now harmless dead filtering.
- Outside `Development`, startup runs `BaoVeTaiKhoanMau`: seed accounts still on their published passwords get new ones, and it refuses to start without `TaiKhoanMau:QuanTri` (env `HOSOMAT_TaiKhoanMau__QuanTri`).
- Static forms (`method="post"`) are submitted once: `wwwroot/hosomat.js` disables the submit button until the next page loads. Form POSTs under `/tai-khoan` (except logout) are rate-limited per source, keyed like the login lock; forwarded headers are trusted from localhost only (the Cloudflare tunnel runs on the same machine). In `Development` the app answers only requests from the machine itself (seed passwords and detailed errors), so a tunnel pointed at a dev instance gets 403.

### Tests

`HoSoMat.Tests/HoTroKiemThu/CsdlKiemThu.cs` seeds an in-memory SQLite template once (BCrypt is slow) and copies it for each test. Fake agents are in `HoTroKiemThu/TacNhanGia.cs`, and the AI-layer test helpers (fake LLM clients) are in `TangAI/HoTro/`. Folders: `TangDuLieu` (DAL), `TangNghiepVu` (BLL), `TangAI`, `TangWeb` (the web app in a `WebApplicationFactory` over its own SQLite copy; `TrinhDuyetThu` posts Blazor forms with their antiforgery token), `CauHinhDI`, `TichHop`. SQLite triggers (`RAISE(IGNORE)`) simulate a concurrent request winning a compare-and-set (`CapNhatCoDieuKienTests`). `CsdlKiemThu.TaoUowFactory(interceptors)` takes the EF interceptors in `HoTroKiemThu/BoChanCsdl.cs`: `GhiChenTruocKhiLuu` writes between a service's duplicate check and its save, and `LoiKhiDocCsdl` makes every read fail like a lost connection (unique-index races in `AuthServiceTests` and `GameSanhVaHienTruongTests`).

Default seed accounts: `nguoichoi`/`NguoiChoi@123`, `bienkich`/`BienKich@123`, `quantri`/`QuanTri@123`.
