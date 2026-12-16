# Hồ Sơ Mật

Game trinh thám chạy trên web (Blazor Server, .NET 10) – đồ án PBL3. Người chơi đóng vai thám tử: khám phá hiện trường,
thu thập manh mối, thẩm vấn nhân vật do AI đóng vai, đối chất bằng bằng chứng rồi buộc tội hung thủ.
Biên kịch soạn vụ án (tự viết hoặc nhờ AI sinh bản nháp); quản trị viên quản lý tài khoản, cấu hình AI và xem
nhật ký.

Mô hình AI mặc định chạy ngay trên máy bằng **Ollama** (miễn phí). **Claude API** là lựa chọn thêm, tính phí.

## 1. Yêu cầu

| Thành phần | Ghi chú |
|---|---|
| .NET 10 SDK | Hoặc Visual Studio 2022 (17.14 trở lên) với workload **ASP.NET and web development** |
| Trình duyệt | Edge hoặc Chrome bản mới |
| SQL Server 2019 trở lên | Bản Express, Developer hoặc LocalDB (nhóm dùng Express trên Windows) |
| Ollama | Khoảng 5 GB đĩa cho model `qwen3:8b` |
| RAM | Nên có 16 GB với `qwen3:8b`; máy 8 GB dùng `qwen3:4b-instruct-2507-q4_K_M` |

Ứng dụng là máy chủ web nên về nguyên tắc chạy được trên Windows, Linux hay macOS; nhóm phát triển và SQL Server
Express chạy trên Windows. Không có card đồ họa rời thì vẫn chạy được, nhưng nhân vật trả lời chậm hơn nhiều.

## 2. Cài đặt và chạy

### Bước 1 – Cài SQL Server

Chọn một trong các bản:

- **SQL Server Express** (khuyên dùng): tải từ trang của Microsoft, cài kiểu *Basic*. Tên máy chủ là
  `localhost\SQLEXPRESS`.
- **SQL Server Developer**: tên máy chủ thường là `localhost`.
- **LocalDB**: đi kèm một số workload của Visual Studio. Kiểm tra bằng lệnh `sqllocaldb info`.

### Bước 2 – Tạo tệp cấu hình

Trong thư mục `HoSoMat.Web`, chép `appsettings.example.json` thành `appsettings.json`:

```powershell
Copy-Item HoSoMat.Web\appsettings.example.json HoSoMat.Web\appsettings.json
```

Sửa dòng `ConnectionStrings` → `HoSoMatDB` cho đúng máy chủ. Trong tệp JSON, **mỗi dấu `\` phải viết thành `\\`**.

SQL Server Express:

```json
"HoSoMatDB": "Server=localhost\\SQLEXPRESS;Database=HoSoMatDB;Trusted_Connection=True;TrustServerCertificate=True"
```

LocalDB:

```json
"HoSoMatDB": "Server=(localdb)\\MSSQLLocalDB;Database=HoSoMatDB;Trusted_Connection=True;TrustServerCertificate=True"
```

`Trusted_Connection=True` là đăng nhập bằng tài khoản Windows đang dùng; tài khoản đó cần quyền tạo cơ sở dữ liệu.
`appsettings.json` đã nằm trong `.gitignore`: **không đưa tệp này (hay mật khẩu) lên Git**.

### Bước 3 – Cơ sở dữ liệu (không bắt buộc làm tay)

Lần chạy đầu, ứng dụng **tự tạo** CSDL `HoSoMatDB`, các bảng và dữ liệu mẫu.

Nếu muốn tự tạo lược đồ trước, mở `database\schema.sql` bằng SQL Server Management Studio rồi chạy, hoặc:

```powershell
sqlcmd -S localhost\SQLEXPRESS -E -f 65001 -i database\schema.sql
```

(`-f 65001` để đọc đúng tiếng Việt.) Khi mở ứng dụng, phần còn thiếu (tài khoản mẫu, vụ án mẫu) được nạp thêm.

### Bước 4 – Cài Ollama và tải model

1. Cài Ollama từ <https://ollama.com>.
2. Tải model:

   ```powershell
   ollama pull qwen3:8b
   ```

3. Trên Windows, Ollama thường tự chạy nền sau khi cài. Nếu chưa, chạy `ollama serve`.

**Máy yếu:** `ollama pull qwen3:4b-instruct-2507-q4_K_M` (bản không suy nghĩ; tên `qwen3:4b` nay là bản *Thinking*,
chạy trên CPU rất chậm), sau đó đăng nhập `quantri`, vào **Cấu hình AI**, đổi model của **cả 4 agent** sang tên này và
bấm **Lưu**. Nếu hay bị quá thời gian, tăng ô **Chờ (giây)**. Model càng nhỏ, nhân vật trả lời và thẩm phán chấm càng
kém.

#### Máy chủ chỉ có CPU (RAM 8 GB)

Trên máy của nhóm (i5 4 nhân, 8 GB, model như trên), một lần gọi mô hình mất khoảng một phút, và một câu hỏi có thể gọi
nhiều lần. Trong **Cấu hình AI**:

- **Chờ (giây)**: 300 cho Nghi phạm và Trợ lý, 600 cho Thẩm phán. Thời gian chờ tính cả lúc yêu cầu xếp hàng ở Ollama.
- **Biên kịch**: bỏ chọn **Bật AI**, hoặc chuyển sang Claude (Bước 5). Trên CPU một lần soạn vụ án không xong trong
  600 giây mà chiếm Ollama suốt thời gian đó, người chơi phải chờ theo. Máy chủ chỉ soạn một vụ án mỗi lúc.

Phía Ollama:

- Ứng dụng gửi cùng một cửa sổ ngữ cảnh (`num_ctx`) cho mọi agent, lấy từ khóa `AI:OllamaNumCtx` trong
  `appsettings.json` (mặc định 8192), vì Ollama nạp lại model mỗi khi giá trị này đổi. Bộ nhớ KV tốn khoảng 1,1 GB ở
  8192 và 2,3 GB ở 16384; chỉ nâng lên 16384 khi để Biên kịch chạy bằng Ollama trên máy dư RAM.
- Giữ `OLLAMA_NUM_PARALLEL` mặc định (1) trừ khi dư RAM: mỗi khe thêm một bộ nhớ KV. Có 2 khe thì người chơi vẫn được
  trả lời trong lúc một lượt dài (như soạn vụ án) đang chạy.
- Các biến khác của Ollama để mặc định: ứng dụng tự gửi `num_ctx` và thời gian giữ model trong RAM
  (`AI:OllamaKeepAlivePhut`, mặc định 30 phút) kèm mỗi yêu cầu, và cả 4 agent dùng chung một model.

| Ollama, model như trên | RAM ước tính (số lớn: bộ đệm lời nhắc đầy) |
|---|---|
| num_ctx 8192, 1 khe | 3,6–4,7 GB |
| num_ctx 16384, 1 khe | 4,8–7,1 GB |
| num_ctx 8192, 2 khe | 4,8–7,1 GB |

Máy 8 GB còn phải chứa Windows, SQL Server và ứng dụng, nên chỉ dòng đầu là an toàn.

### Bước 5 (tùy chọn) – Dùng Claude API

Claude **tính phí theo token**, và một câu hỏi có thể gọi mô hình nhiều lần.

1. Tạo khóa API tại <https://platform.claude.com>.
2. Đặt biến môi trường rồi **mở lại** cửa sổ lệnh (và Visual Studio):

   ```powershell
   setx ANTHROPIC_API_KEY "khoa-cua-ban"
   ```

3. Đăng nhập `quantri` → **Cấu hình AI** → đổi **Nhà cung cấp** sang `Claude` cho agent muốn dùng → **Lưu** →
   **Kiểm tra kết nối**.

Không ghi khóa vào mã nguồn hay `appsettings.json`.

### Bước 6 – Chạy

Từ thư mục chứa `HoSoMat.sln`:

```powershell
dotnet run --project HoSoMat.Web
```

Hoặc mở `HoSoMat.sln` bằng Visual Studio 2022, đặt `HoSoMat.Web` làm *Startup Project* rồi nhấn **F5**.

Mở <http://localhost:5080>. Thay cho tệp cấu hình có thể đặt biến môi trường, ví dụ
`$env:HOSOMAT_ConnectionStrings__HoSoMatDB = "Server=localhost\SQLEXPRESS;Database=HoSoMatDB;Trusted_Connection=True;TrustServerCertificate=True"`.

**Chạy công khai** (môi trường khác `Development`, ví dụ bản publish): nếu `quantri` vẫn còn mật khẩu công khai
`QuanTri@123`, ứng dụng **không khởi động** cho tới khi đặt mật khẩu mới qua biến môi trường
`HOSOMAT_TaiKhoanMau__QuanTri`; lần khởi động đó đổi mật khẩu `quantri` sang giá trị này. `bienkich` và `nguoichoi`
còn mật khẩu công khai thì nhận mật khẩu ở `HOSOMAT_TaiKhoanMau__BienKich` / `HOSOMAT_TaiKhoanMau__NguoiChoi`, bỏ trống
thì nhận mật khẩu ngẫu nhiên. Không ghi các mật khẩu này vào tệp. Bản `Development` (`dotnet run` như trên) chỉ trả lời
yêu cầu từ chính máy chạy nó, nên đừng trỏ đường hầm công khai vào bản này. Triển khai công khai: xem **mục 8**.

## 3. Tài khoản mặc định

| Tên đăng nhập | Mật khẩu | Vai trò |
|---|---|---|
| `nguoichoi` | `NguoiChoi@123` | Người chơi |
| `bienkich` | `BienKich@123` | Biên kịch |
| `quantri` | `QuanTri@123` | Quản trị |

Đây là mật khẩu công khai của dữ liệu mẫu: **hãy đổi** trong màn hình **Hồ sơ cá nhân** sau khi đăng nhập lần đầu
(khi chạy ở môi trường khác `Development`, ứng dụng tự đổi mật khẩu công khai — xem **Chạy công khai** ở Bước 6).

## 4. Cách chơi vụ án mẫu “Đêm mưa ở biệt thự Hoa Sứ”

1. Đăng nhập `nguoichoi`, ở **Sảnh vụ án** bấm **Bắt đầu**.
2. Ở **Hiện trường**: đọc bối cảnh, đi qua từng địa điểm và bấm **Xem xét** để thu vật chứng.
3. **Thẩm vấn** từng nhân vật. Lời khai đầu tiên chưa chắc đã đúng. Hỏi lịch sự để tạo lòng tin; khi có vật chứng
   liên quan, bấm **Đưa bằng chứng** để đối chất. Có những manh mối chỉ lấy được qua lời khai. Mỗi lượt chơi hỏi
   được tối đa 300 câu (mọi nhân vật cộng lại). Mở lại một cuộc thẩm vấn chỉ hiện 200 tin nhắn gần nhất; tin cũ hơn
   vẫn được lưu và manh mối đã khai vẫn nằm trong sổ tay.
4. **Sổ tay** gom manh mối, cho ghi chú riêng và xin gợi ý (tối đa 3 lần, mỗi lần trừ 50 điểm). Ghi chú (tự lưu khi
   rời sổ tay) và các gợi ý đã nhận được lưu trong CSDL theo từng lượt chơi.
5. Bấm **Kết luận**: chọn nghi phạm, viết lập luận (ít nhất 30 ký tự). Nộp rồi không sửa được.

Thắng khi chỉ đúng hung thủ. Điểm = 500 (đúng hung thủ) + 200 (đủ manh mối bắt buộc) + 3 × điểm lập luận (0–100)
− 50 × số gợi ý − 2 × số phút chơi quá 30 phút (phạt thời gian tối đa 200; điểm không âm).

Bảng xếp hạng chỉ cộng điểm của lượt kết luận đầu tiên ở mỗi vụ án (chơi lại không cộng thêm) và không tính lượt
**Chơi thử** của tác giả.

## 5. Chạy kiểm thử

```powershell
dotnet test
```

Kiểm thử dùng SQLite trong bộ nhớ và đối tượng giả: không cần SQL Server, Ollama hay khóa Claude. Nhóm `TangWeb`
chạy ứng dụng web trong bộ nhớ và gửi yêu cầu HTTP như trình duyệt (đăng nhập, cookie, chống giả mạo biểu mẫu).

Nhóm `TichHop` mặc định **bị bỏ qua**. Muốn chạy trên SQL Server thật, đặt biến `HOSOMAT_SQLSERVER` (trong
PowerShell chỉ viết một dấu `\`):

```powershell
$env:HOSOMAT_SQLSERVER = "Server=localhost\SQLEXPRESS;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test
```

Mỗi ca tạo một CSDL tạm `HoSoMat_KT_...` rồi xóa. Nhóm này đã chạy đạt trên SQL Server Express (12/2026).

### Đổi lược đồ CSDL

Ứng dụng tự áp migration mới khi khởi động. Khi sửa entity, tạo migration bằng công cụ đã ghim phiên bản trong repo:

```powershell
dotnet tool restore
dotnet ef migrations add TenMigration --project HoSoMat.DAL
```

Sau đó cập nhật `database/schema.sql` cho khớp, kể cả thêm một dòng vào `__EFMigrationsHistory` ở cuối script.

## 6. Cấu trúc solution

| Project | Vai trò |
|---|---|
| `HoSoMat.DTO` | Đối tượng truyền dữ liệu và hằng số luật chơi |
| `HoSoMat.DAL` | Entity Framework Core: entity, repository, migration, dữ liệu mẫu |
| `HoSoMat.BLL` | Nghiệp vụ: đăng nhập, lượt chơi, chấm điểm, soạn và kiểm tra vụ án, quản trị |
| `HoSoMat.AI` | Kết nối Ollama/Claude, công cụ và 4 agent: nghi phạm, trợ lý, thẩm phán, biên kịch |
| `HoSoMat.Web` | Giao diện web Blazor Server; điểm khởi động của ứng dụng |
| `HoSoMat.Tests` | Kiểm thử xUnit cho DTO/DAL/BLL/AI/Web |
| `database/` | Script tạo CSDL SQL Server |

Luật thắng/thua và điểm số do mã C# quyết định, không do mô hình AI.

## 7. Xử lý sự cố

**Báo “Không khởi tạo được cơ sở dữ liệu”**

- Mở `services.msc`, kiểm tra dịch vụ *SQL Server (SQLEXPRESS)* đang chạy. Với LocalDB:
  `sqllocaldb start MSSQLLocalDB`.
- Kiểm tra tên máy chủ và dấu `\\` trong `appsettings.json`. Không có tệp này thì ứng dụng dùng `Server=localhost`.
- Lỗi đăng nhập/quyền: tài khoản Windows chưa được cấp quyền tạo CSDL trên SQL Server.
- Sửa xong phải đóng rồi mở lại ứng dụng.

**Nhân vật chỉ trả lời câu có sẵn, hoặc báo không kết nối được Ollama**

- Mở ứng dụng Ollama hoặc chạy `ollama serve`; thử mở <http://localhost:11434> trên trình duyệt.
- Dùng nút **Kiểm tra kết nối** trong **Cấu hình AI**.

**“Máy chưa có model …”** – chạy đúng lệnh `ollama pull <tên model>` mà ứng dụng gợi ý.

**“Model … không hỗ trợ gọi công cụ (tools)”** – chọn model có hỗ trợ tools, ví dụ `qwen3:8b`, `qwen3:4b`,
`llama3.1:8b`.

**Trả lời quá chậm hoặc quá thời gian chờ** – dùng model nhỏ hơn, tắt bớt chương trình nặng, tăng **Chờ (giây)**; máy
chỉ có CPU xem **Máy chủ chỉ có CPU** ở Bước 4.

**“Hết lượt” AI trong ngày**

Hạn mức tính theo **số lần gọi mô hình**, không phải số câu hỏi: mỗi câu hỏi có thể tốn **2–7 lần gọi**. Mặc định
mỗi tài khoản mỗi ngày: nghi phạm 300, trợ lý 30, thẩm phán 20, biên kịch 10. Quản trị viên tăng ô **Lượt/ngày**
trong **Cấu hình AI** nếu cần.

**Không xóa được vụ án hoặc nhân vật** – đã có người chơi khác (không phải tác giả) chơi vụ án. Hãy chuyển sang
*Đã ẩn*. Manh mối thì không xóa được khi người chơi khác đã thu thập hoặc nó đang mở khóa bí mật/ký ức. Lượt
**Chơi thử** của tác giả không chặn việc xóa.

**Sửa vụ án đã xuất bản bị từ chối** – thay đổi đó làm vụ án không hợp lệ. Chuyển vụ án về *Bản nháp*, sửa xong
rồi xuất bản lại.

**Không đổi được email** – mỗi tài khoản chỉ được 5 lần thử đổi email (tính cả lần bị từ chối) trong 60 phút; chờ số
phút ghi trong thông báo. Đổi họ tên mà giữ nguyên email thì vẫn lưu được.

**Đăng nhập bị khóa** – sai mật khẩu 5 lần thì bị khóa 15 phút. Trên bản web chỉ máy (địa chỉ IP) đã nhập sai bị chặn;
đăng nhập từ nơi khác vẫn được. Quản trị viên Đặt lại mật khẩu thì vào được ngay.

**“Bad Request - Invalid Hostname” (400)** – tên miền trên thanh địa chỉ chưa có trong `AllowedHosts` (mục 8). Thêm
tên miền đó rồi khởi động lại ứng dụng.

**Dịch vụ HoSoMat không chạy** – xem Event Viewer → *Windows Logs* → *Application*, nguồn `HoSoMat.Web`. Thường gặp:
chưa chạy tay lần đầu (thiếu `HOSOMAT_TaiKhoanMau__QuanTri`) hoặc tài khoản `NT SERVICE\HoSoMat` chưa có quyền trên
CSDL.

**Dịch vụ chạy nhưng mọi trang báo lỗi** – nếu Event Viewer (như trên) có “An error occurred while reading the key
ring” thì tài khoản `NT SERVICE\HoSoMat` chưa có quyền trên thư mục `BaoVeDuLieu:ThuMucKhoa`: chạy lại lệnh `icacls`
ở mục 8 bước 2.

## 8. Triển khai công khai (dịch vụ Windows + Cloudflare Tunnel)

Ứng dụng chạy cùng máy với SQL Server và Ollama, chỉ nghe `localhost`; Cloudflare Tunnel đưa tên miền công khai (HTTPS)
về cổng đó. Chạy các lệnh trong **Windows PowerShell quyền quản trị**, từ thư mục chứa `HoSoMat.sln`. Ví dụ dưới cài vào
`D:\HoSoMat`, tên miền `hosomat.example.com`, CSDL riêng `HoSoMatCongKhai` (không dùng chung CSDL phát triển: lần chạy
công khai đầu tiên đổi mật khẩu tài khoản mẫu).

**1. Xuất bản và cấu hình**

```powershell
dotnet publish HoSoMat.Web -c Release -r win-x64 --self-contained true -o D:\HoSoMat
Copy-Item D:\HoSoMat\appsettings.example.json D:\HoSoMat\appsettings.json
```

Bản tự chứa (`--self-contained true`) mang theo .NET 10 nên dịch vụ chạy được cả khi máy chỉ có SDK cài ở thư mục riêng:
dịch vụ không thấy `DOTNET_ROOT` hay `PATH` của tài khoản bạn. Bản vá .NET chỉ tới khi xuất bản lại (Bước 6).

Trong `D:\HoSoMat\appsettings.json`: sửa `Database=` của chuỗi kết nối thành `HoSoMatCongKhai`, điền hai khóa có sẵn
`AllowedHosts`, `BaoVeDuLieu` và thêm khóa `Urls`, để có:

```json
"Urls": "http://localhost:5000",
"AllowedHosts": "hosomat.example.com;localhost",
"BaoVeDuLieu": { "ThuMucKhoa": "C:\\ProgramData\\HoSoMat\\KhoaBaoVe" },
```

- `AllowedHosts`: tên miền được phép, ngăn bằng `;` (tên khác nhận 400). Bỏ trống thì chỉ nhận `localhost`,
  `127.0.0.1`, `[::1]`. Không dùng `*`.
- `BaoVeDuLieu:ThuMucKhoa`: khóa ký cookie đăng nhập và biểu mẫu, mã hóa DPAPI cấp máy, nằm ngoài thư mục cài đặt nên
  cài lại hay đổi tài khoản chạy dịch vụ không làm ai bị đăng xuất. Mất thư mục này thì mọi người đăng nhập lại.
- Sửa cấu hình xong phải khởi động lại dịch vụ. Không đặt `ASPNETCORE_FORWARDEDHEADERS_ENABLED`: ứng dụng đã chỉ tin
  forwarded headers từ `localhost` (cloudflared).

**2. Tạo dịch vụ** chạy bằng tài khoản ảo `NT SERVICE\HoSoMat` (ít quyền), phụ thuộc dịch vụ SQL Server. Thư mục
khóa chỉ tài khoản đó cùng quản trị viên đọc được; thư mục cài đặt chỉ quản trị viên ghi được (để mặc định thì tài
khoản nào trên máy cũng thay được tệp mà dịch vụ chạy):

```powershell
sc.exe create HoSoMat binPath= "D:\HoSoMat\HoSoMat.Web.exe" obj= "NT SERVICE\HoSoMat" start= delayed-auto depend= 'MSSQL$SQLEXPRESS'
sc.exe failure HoSoMat reset= 86400 actions= restart/60000
New-EventLog -LogName Application -Source HoSoMat.Web
New-Item -ItemType Directory -Force C:\ProgramData\HoSoMat\KhoaBaoVe
icacls C:\ProgramData\HoSoMat\KhoaBaoVe /inheritance:r /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "NT SERVICE\HoSoMat:(OI)(CI)M"
icacls D:\HoSoMat /inheritance:r /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "NT SERVICE\HoSoMat:(OI)(CI)RX"
```

**3. Chạy tay lần đầu** để tạo CSDL và đổi mật khẩu tài khoản mẫu (**Chạy công khai**, Bước 6). Chạy **từng dòng
một**, đừng dán cả khối: `Read-Host` sẽ đọc các dòng dán sau làm mật khẩu. Mật khẩu gõ hai lần, không hiện lên màn
hình và không nằm lại trong lịch sử lệnh; hai lần không khớp thì biến môi trường không được đặt và ứng dụng từ chối chạy.

```powershell
Set-Location D:\HoSoMat   # phải đứng trong thư mục cài đặt thì mới đọc appsettings.json
$mk = 'Mật khẩu quản trị mới', 'Nhập lại' | ForEach-Object { [Net.NetworkCredential]::new('', (Read-Host $_ -AsSecureString)).Password }
if ($mk[0] -ceq $mk[1]) { $env:HOSOMAT_TaiKhoanMau__QuanTri = $mk[0] } else { 'Hai lần nhập không khớp: chạy lại dòng trên.' }
.\HoSoMat.Web.exe
```

Thấy `Application started` thì mở `http://localhost:5000` và đăng nhập `quantri` bằng mật khẩu vừa đặt. Không vào được
thì nhấn Ctrl+C, xóa CSDL (`sqlcmd -S "localhost\SQLEXPRESS" -E -Q "DROP DATABASE HoSoMatCongKhai"`) rồi làm lại bước
này. Vào được thì nhấn Ctrl+C, xóa mật khẩu khỏi phiên PowerShell, cấp quyền CSDL cho dịch vụ và khởi động nó:

```powershell
Remove-Item Env:HOSOMAT_TaiKhoanMau__QuanTri; Remove-Variable mk
sqlcmd -S "localhost\SQLEXPRESS" -E -Q "CREATE LOGIN [NT SERVICE\HoSoMat] FROM WINDOWS; USE HoSoMatCongKhai; CREATE USER [NT SERVICE\HoSoMat]; ALTER ROLE db_owner ADD MEMBER [NT SERVICE\HoSoMat];"
Start-Service HoSoMat
```

**4. Cloudflare Tunnel** – trên dashboard Cloudflare, *Networking* → *Tunnels* → *Create a tunnel* (cloudflared), chạy
lệnh cài cho Windows mà trang đưa ra (`cloudflared.exe service install <token>`). Trong tab *Routes* của tunnel thêm
*Published application*: tên miền `hosomat.example.com`, Service URL `http://localhost:5000`. Bật *Always Use HTTPS*
cho tên miền. Chỉ đưa cổng của ứng dụng ra tunnel, **không** đưa SQL Server. Giới hạn 10 lần gửi biểu mẫu tài khoản
(đăng nhập, đăng ký, đổi mật khẩu) mỗi phút tính theo IP công khai của người dùng, nên cả lớp dùng chung một mạng sẽ
chia nhau giới hạn này: dặn mọi người tick **Ghi nhớ trên máy này** khi đăng nhập.

**5. Ollama và khóa Claude** – Ollama không có xác thực: giữ nó chỉ nghe `127.0.0.1` như mặc định (đừng đặt
`OLLAMA_HOST=0.0.0.0`) và không đưa cổng 11434 ra tunnel. Ollama trên Windows chạy theo phiên đăng nhập; muốn nhân vật
trả lời được cả khi máy khởi động lại mà chưa ai đăng nhập, tạo tác vụ Task Scheduler chạy `ollama serve` lúc khởi động
bằng tài khoản đã tải model. Chọn model và tinh chỉnh Ollama: xem **Máy chủ chỉ có CPU** ở Bước 4. Dịch vụ không thấy
biến môi trường của tài khoản bạn: nếu dùng Claude, thêm giá trị `Environment` (REG_MULTI_SZ) chứa dòng
`ANTHROPIC_API_KEY=...` vào khóa registry `HKLM\SYSTEM\CurrentControlSet\Services\HoSoMat` rồi khởi động lại dịch vụ.
Tài khoản cục bộ khác đọc được giá trị này, nên chỉ đặt khóa API theo cách này trên máy dành riêng cho ứng dụng.

**6. Cập nhật** – dừng dịch vụ (nó đang giữ các tệp trong thư mục cài đặt), lấy mã mới, xuất bản đè lên rồi khởi động
lại. Bản xuất bản không chứa `appsettings.json` nên cấu hình công khai được giữ nguyên; CSDL tự nâng cấp khi dịch vụ
khởi động.

```powershell
Stop-Service HoSoMat
git pull
dotnet publish HoSoMat.Web -c Release -r win-x64 --self-contained true -o D:\HoSoMat
Start-Service HoSoMat
```
