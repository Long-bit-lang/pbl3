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
| RAM | Nên có 16 GB với `qwen3:8b`; máy 8 GB dùng `qwen3:4b` |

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

**Máy yếu:** `ollama pull qwen3:4b`, sau đó đăng nhập `quantri`, vào **Cấu hình AI**, đổi model của **cả 4 agent**
sang `qwen3:4b` và bấm **Lưu**. Nếu hay bị quá thời gian, tăng ô **Chờ (giây)**. Model càng nhỏ, nhân vật trả lời và
thẩm phán chấm càng kém.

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
yêu cầu từ chính máy chạy nó, nên đừng trỏ đường hầm công khai vào bản này.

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

**Trả lời quá chậm hoặc quá thời gian chờ** – dùng model nhỏ hơn, tắt bớt chương trình nặng, tăng **Chờ (giây)**.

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
