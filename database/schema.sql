/* =========================================================
   HỒ SƠ MẬT – Game trinh thám ứng dụng AI Agent
   Script tạo cơ sở dữ liệu (SQL Server 2019+)
   ========================================================= */
IF DB_ID(N'HoSoMatDB') IS NULL
    CREATE DATABASE HoSoMatDB;
GO
USE HoSoMatDB;
GO
-- Cần cho chỉ mục có lọc (sqlcmd mặc định QUOTED_IDENTIFIER OFF)
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ---------- 1. Tài khoản & phân quyền ---------- */
CREATE TABLE VaiTro (
    MaVaiTro    INT IDENTITY(1,1) PRIMARY KEY,
    TenVaiTro   NVARCHAR(50)  NOT NULL UNIQUE,   -- NguoiChoi | BienKich | QuanTri
    MoTa        NVARCHAR(255) NULL
);

CREATE TABLE TaiKhoan (
    MaTaiKhoan      INT IDENTITY(1,1) PRIMARY KEY,
    TenDangNhap     VARCHAR(50)   NOT NULL UNIQUE,
    MatKhauHash     VARCHAR(100)  NOT NULL,        -- BCrypt
    HoTen           NVARCHAR(100) NOT NULL,
    Email           VARCHAR(100)  NULL,           -- UNIQUE khi khác NULL (chỉ mục lọc bên dưới)
    MaVaiTro        INT           NOT NULL REFERENCES VaiTro(MaVaiTro),
    TrangThai       BIT           NOT NULL DEFAULT 1, -- 1: hoạt động, 0: khóa
    SoLanSaiMatKhau TINYINT       NOT NULL DEFAULT 0,
    KhoaDen         DATETIME2     NULL,           -- khóa tạm sau 5 lần sai
    NgayTao         DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
    LanDangNhapCuoi DATETIME2     NULL
);

/* ---------- 2. Nội dung vụ án ---------- */
CREATE TABLE VuAn (
    MaVuAn      INT IDENTITY(1,1) PRIMARY KEY,
    TenVuAn     NVARCHAR(150) NOT NULL,
    TomTat      NVARCHAR(500) NOT NULL,
    BoiCanh     NVARCHAR(MAX) NOT NULL,
    DoKho       TINYINT       NOT NULL CHECK (DoKho BETWEEN 1 AND 5),
    MaHungThu   INT           NULL,               -- FK tới NhanVat, thêm sau
    DongCo      NVARCHAR(500) NULL,
    TrangThai   VARCHAR(20)   NOT NULL DEFAULT 'Nhap'
                CHECK (TrangThai IN ('Nhap','XuatBan','An')),
    MaNguoiTao  INT           NOT NULL REFERENCES TaiKhoan(MaTaiKhoan),
    NgayTao     DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);

CREATE TABLE DiaDiem (
    MaDiaDiem   INT IDENTITY(1,1) PRIMARY KEY,
    MaVuAn      INT           NOT NULL REFERENCES VuAn(MaVuAn),
    TenDiaDiem  NVARCHAR(100) NOT NULL,
    MoTa        NVARCHAR(MAX) NULL,
    HinhAnh     NVARCHAR(255) NULL
);

CREATE TABLE NhanVat (
    MaNhanVat     INT IDENTITY(1,1) PRIMARY KEY,
    MaVuAn        INT           NOT NULL REFERENCES VuAn(MaVuAn),
    HoTen         NVARCHAR(100) NOT NULL,
    Tuoi          TINYINT       NULL,
    NgheNghiep    NVARCHAR(100) NULL,
    QuanHeNanNhan NVARCHAR(200) NULL,
    TinhCach      NVARCHAR(500) NOT NULL,
    CachNoiChuyen NVARCHAR(500) NOT NULL,
    LaNanNhan     BIT           NOT NULL DEFAULT 0,
    HinhAnh       NVARCHAR(255) NULL
);

ALTER TABLE VuAn ADD CONSTRAINT FK_VuAn_HungThu
    FOREIGN KEY (MaHungThu) REFERENCES NhanVat(MaNhanVat);

CREATE TABLE ManhMoi (
    MaManhMoi      INT IDENTITY(1,1) PRIMARY KEY,
    MaVuAn         INT           NOT NULL REFERENCES VuAn(MaVuAn),
    TenManhMoi     NVARCHAR(150) NOT NULL,
    MoTa           NVARCHAR(MAX) NOT NULL,
    Loai           VARCHAR(20)   NOT NULL CHECK (Loai IN ('VatChung','LoiKhai','TaiLieu')),
    MaDiaDiem      INT           NULL REFERENCES DiaDiem(MaDiaDiem),
    MaNhanVatNguon INT           NULL REFERENCES NhanVat(MaNhanVat),
    LaBatBuoc      BIT           NOT NULL DEFAULT 0,
    CONSTRAINT CK_ManhMoi_Nguon CHECK (MaDiaDiem IS NOT NULL OR MaNhanVatNguon IS NOT NULL)
);

CREATE TABLE BiMat (
    MaBiMat         INT IDENTITY(1,1) PRIMARY KEY,
    MaNhanVat       INT           NOT NULL REFERENCES NhanVat(MaNhanVat),
    NoiDung         NVARCHAR(MAX) NOT NULL,
    MucDo           TINYINT       NOT NULL CHECK (MucDo BETWEEN 1 AND 3),
    MaManhMoiMoKhoa INT           NULL REFERENCES ManhMoi(MaManhMoi)
);

CREATE TABLE KyUc (
    MaKyUc            INT IDENTITY(1,1) PRIMARY KEY,
    MaNhanVat         INT           NOT NULL REFERENCES NhanVat(MaNhanVat),
    ChuDe             NVARCHAR(100) NOT NULL,
    NoiDung           NVARCHAR(MAX) NOT NULL,
    LaSuThat          BIT           NOT NULL DEFAULT 1,  -- 0: lời khai giả
    MaManhMoiDieuKien INT           NULL REFERENCES ManhMoi(MaManhMoi)
);

CREATE TABLE DongThoiGian (
    MaSuKien   INT IDENTITY(1,1) PRIMARY KEY,
    MaVuAn     INT           NOT NULL REFERENCES VuAn(MaVuAn),
    ThoiDiem   TIME(0)       NOT NULL,
    MoTa       NVARCHAR(500) NOT NULL,
    MaNhanVat  INT           NULL REFERENCES NhanVat(MaNhanVat),
    MaDiaDiem  INT           NULL REFERENCES DiaDiem(MaDiaDiem),
    LaSuThat   BIT           NOT NULL DEFAULT 1
);

CREATE TABLE CauTraLoiDuPhong (
    MaCau      INT IDENTITY(1,1) PRIMARY KEY,
    MaNhanVat  INT           NULL REFERENCES NhanVat(MaNhanVat), -- NULL: dùng chung
    TinhHuong  VARCHAR(30)   NOT NULL,   -- ChaoHoi | KhongBiet | TucGian | MatKetNoi
    NoiDung    NVARCHAR(500) NOT NULL
);

/* ---------- 3. Lượt chơi ---------- */
CREATE TABLE LuotChoi (
    MaLuotChoi   INT IDENTITY(1,1) PRIMARY KEY,
    MaTaiKhoan   INT         NOT NULL REFERENCES TaiKhoan(MaTaiKhoan),
    MaVuAn       INT         NOT NULL REFERENCES VuAn(MaVuAn),
    BatDau       DATETIME2   NOT NULL DEFAULT SYSDATETIME(),
    KetThuc      DATETIME2   NULL,
    TrangThai    VARCHAR(20) NOT NULL DEFAULT 'DangChoi'
                 CHECK (TrangThai IN ('DangChoi','Thang','Thua','Bo')),
    SoGoiYDaDung TINYINT     NOT NULL DEFAULT 0,
    Diem         INT         NULL,
    GhiChu       NVARCHAR(MAX) NULL      -- ghi chú riêng của người chơi trong sổ tay
);

CREATE TABLE PhienThamVan (
    MaPhien    INT IDENTITY(1,1) PRIMARY KEY,
    MaLuotChoi INT       NOT NULL REFERENCES LuotChoi(MaLuotChoi),
    MaNhanVat  INT       NOT NULL REFERENCES NhanVat(MaNhanVat),
    BatDau     DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    KetThuc    DATETIME2 NULL
);

CREATE TABLE TinNhan (
    MaTinNhan        BIGINT IDENTITY(1,1) PRIMARY KEY,
    MaPhien          INT           NOT NULL REFERENCES PhienThamVan(MaPhien),
    NguoiGui         VARCHAR(10)   NOT NULL CHECK (NguoiGui IN ('NguoiChoi','NPC')),
    NoiDung          NVARCHAR(MAX) NOT NULL,
    MaManhMoiDinhKem INT           NULL REFERENCES ManhMoi(MaManhMoi),
    ThoiGian         DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);

CREATE TABLE ManhMoiDaThu (
    MaLuotChoi INT         NOT NULL REFERENCES LuotChoi(MaLuotChoi),
    MaManhMoi  INT         NOT NULL REFERENCES ManhMoi(MaManhMoi),
    NguonThu   VARCHAR(20) NOT NULL CHECK (NguonThu IN ('KhamPha','ThamVan','GoiY')),
    ThoiGian   DATETIME2   NOT NULL DEFAULT SYSDATETIME(),
    PRIMARY KEY (MaLuotChoi, MaManhMoi)
);

CREATE TABLE ThaiDoNPC (
    MaLuotChoi  INT       NOT NULL REFERENCES LuotChoi(MaLuotChoi),
    MaNhanVat   INT       NOT NULL REFERENCES NhanVat(MaNhanVat),
    DoTinTuong  TINYINT   NOT NULL DEFAULT 50 CHECK (DoTinTuong  BETWEEN 0 AND 100),
    DoCangThang TINYINT   NOT NULL DEFAULT 20 CHECK (DoCangThang BETWEEN 0 AND 100),
    CapNhatLuc  DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    PRIMARY KEY (MaLuotChoi, MaNhanVat)
);

CREATE TABLE KetLuan (
    MaKetLuan          INT IDENTITY(1,1) PRIMARY KEY,
    MaLuotChoi         INT           NOT NULL UNIQUE REFERENCES LuotChoi(MaLuotChoi),
    MaNhanVatBiBuocToi INT           NOT NULL REFERENCES NhanVat(MaNhanVat),
    LapLuan            NVARCHAR(MAX) NOT NULL,
    DungHungThu        BIT           NOT NULL,
    DiemLapLuan        TINYINT       NULL CHECK (DiemLapLuan BETWEEN 0 AND 100),
    NhanXetAI          NVARCHAR(MAX) NULL,
    ThoiGian           DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);

-- Nội dung gợi ý đã trả điểm: mỗi lượt chơi tối đa một gợi ý cho mỗi cấp độ
CREATE TABLE GoiYDaNhan (
    MaLuotChoi INT           NOT NULL REFERENCES LuotChoi(MaLuotChoi),
    CapDo      TINYINT       NOT NULL CHECK (CapDo >= 1),
    NoiDung    NVARCHAR(MAX) NOT NULL,
    LaDuPhong  BIT           NOT NULL,
    ThoiGian   DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
    PRIMARY KEY (MaLuotChoi, CapDo)
);

/* ---------- 4. AI ---------- */
CREATE TABLE BanNhapVuAn (
    MaBanNhap     INT IDENTITY(1,1) PRIMARY KEY,
    MaNguoiYeuCau INT           NOT NULL REFERENCES TaiKhoan(MaTaiKhoan),
    YeuCauDauVao  NVARCHAR(MAX) NOT NULL,
    NoiDungJson   NVARCHAR(MAX) NOT NULL CHECK (ISJSON(NoiDungJson) = 1),
    KetQuaKiemTra NVARCHAR(MAX) NULL,
    TrangThai     VARCHAR(20)   NOT NULL DEFAULT 'ChoDuyet'
                  CHECK (TrangThai IN ('ChoDuyet','DaDuyet','TuChoi')),
    MaNguoiDuyet  INT           NULL REFERENCES TaiKhoan(MaTaiKhoan),
    GhiChuDuyet   NVARCHAR(500) NULL,
    MaVuAnTao     INT           NULL REFERENCES VuAn(MaVuAn),
    NgayTao       DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
    NgayDuyet     DATETIME2     NULL
);

CREATE TABLE CauHinhAI (
    MaCauHinh          INT IDENTITY(1,1) PRIMARY KEY,
    LoaiAgent          VARCHAR(20)  NOT NULL UNIQUE
                       CHECK (LoaiAgent IN ('NPC','TroLy','ThamPhan','BienKich')),
    NhaCungCap         VARCHAR(20)  NOT NULL DEFAULT 'Ollama'
                       CHECK (NhaCungCap IN ('Ollama','Claude')),
    Model              VARCHAR(50)  NOT NULL DEFAULT 'qwen3:8b',
    MaxTokens          INT          NOT NULL DEFAULT 1024,
    SoLuotToiDaMoiNgay INT          NOT NULL DEFAULT 200,
    ThoiGianChoGiay    INT          NOT NULL DEFAULT 60
                       CHECK (ThoiGianChoGiay BETWEEN 5 AND 600),
    BatAI              BIT          NOT NULL DEFAULT 1,
    NgayCapNhat        DATETIME2    NOT NULL DEFAULT SYSDATETIME()
);

CREATE TABLE AgentLog (
    MaLog      BIGINT IDENTITY(1,1) PRIMARY KEY,
    LoaiAgent  VARCHAR(20)   NOT NULL,
    MaTaiKhoan INT           NOT NULL REFERENCES TaiKhoan(MaTaiKhoan),
    MaLuotChoi INT           NULL REFERENCES LuotChoi(MaLuotChoi),
    Model      VARCHAR(50)   NOT NULL,
    TenTool    VARCHAR(50)   NULL,      -- NULL: lượt gọi mô hình
    DauVao     NVARCHAR(MAX) NULL,
    KetQua     NVARCHAR(MAX) NULL,
    TokenVao   INT           NULL,
    TokenRa    INT           NULL,
    ThoiGianMs INT           NULL,
    CoLoi      BIT           NOT NULL DEFAULT 0,
    ThoiDiem   DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);

/* ---------- 5. Chỉ mục ---------- */
-- UNIQUE thường của SQL Server chỉ cho phép một giá trị NULL, nên dùng chỉ mục lọc
CREATE UNIQUE INDEX UX_TaiKhoan_Email ON TaiKhoan(Email) WHERE Email IS NOT NULL;
-- Mỗi tài khoản chỉ có một lượt đang chơi cho mỗi vụ án (chặn hai thẻ cùng bấm "Bắt đầu")
CREATE UNIQUE INDEX UX_LuotChoi_DangChoi ON LuotChoi(MaTaiKhoan, MaVuAn) WHERE TrangThai = 'DangChoi';
CREATE INDEX IX_TinNhan_Phien      ON TinNhan(MaPhien, ThoiGian);
CREATE INDEX IX_LuotChoi_TaiKhoan  ON LuotChoi(MaTaiKhoan, TrangThai);
CREATE INDEX IX_KyUc_NhanVat       ON KyUc(MaNhanVat, ChuDe);
CREATE INDEX IX_AgentLog_ThoiDiem  ON AgentLog(ThoiDiem, LoaiAgent);
CREATE INDEX IX_AgentLog_TaiKhoan  ON AgentLog(MaTaiKhoan, ThoiDiem);
GO

/* ---------- 6. View bảng xếp hạng ---------- */
CREATE VIEW vw_BangXepHang AS
SELECT tk.MaTaiKhoan, tk.HoTen,
       COUNT(CASE WHEN lc.ThuTu = 1 AND lc.TrangThai = 'Thang' THEN 1 END) AS SoVuDaPha,
       COUNT(lc.MaLuotChoi) AS SoLuotChoi,
       ISNULL(SUM(CASE WHEN lc.ThuTu = 1 AND lc.TrangThai IN ('Thang','Thua') THEN lc.Diem END), 0) AS TongDiem
FROM TaiKhoan tk
LEFT JOIN (
    -- Chỉ lượt kết luận (Thắng/Thua) ĐẦU TIÊN của mỗi cặp (tài khoản, vụ án) có ThuTu = 1 được tính điểm
    -- và vụ đã phá. Lượt tác giả chơi vụ án của chính mình (chơi thử) bị loại khỏi cả ba cột.
    SELECT l.MaLuotChoi, l.MaTaiKhoan, l.TrangThai, l.Diem,
           ROW_NUMBER() OVER (PARTITION BY l.MaTaiKhoan, l.MaVuAn
               ORDER BY CASE WHEN l.TrangThai IN ('Thang','Thua') THEN 0 ELSE 1 END, l.KetThuc, l.MaLuotChoi) AS ThuTu
    FROM LuotChoi l
    JOIN VuAn v ON v.MaVuAn = l.MaVuAn AND v.MaNguoiTao <> l.MaTaiKhoan
) lc ON lc.MaTaiKhoan = tk.MaTaiKhoan
GROUP BY tk.MaTaiKhoan, tk.HoTen;
GO

/* ---------- 7. Thủ tục: kiểm tra hạn mức AI trong ngày ---------- */
CREATE PROCEDURE sp_KiemTraHanMucAI
    @MaTaiKhoan INT,
    @LoaiAgent  VARCHAR(20),
    @ConLuot    BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @ToiDa INT, @DaDung INT, @Bat BIT;
    SELECT @ToiDa = SoLuotToiDaMoiNgay, @Bat = BatAI
    FROM CauHinhAI WHERE LoaiAgent = @LoaiAgent;

    SELECT @DaDung = COUNT(*) FROM AgentLog
    WHERE MaTaiKhoan = @MaTaiKhoan AND LoaiAgent = @LoaiAgent
      AND TenTool IS NULL
      AND ThoiDiem >= CAST(CAST(SYSDATETIME() AS DATE) AS DATETIME2);

    SET @ConLuot = CASE WHEN ISNULL(@Bat, 0) = 1 AND @DaDung < ISNULL(@ToiDa, 0)
                        THEN 1 ELSE 0 END;
END;
GO

/* ---------- 8. Dữ liệu khởi tạo ---------- */
INSERT INTO VaiTro (TenVaiTro, MoTa) VALUES
 (N'NguoiChoi', N'Chơi game, xem lịch sử và bảng xếp hạng'),
 (N'BienKich',  N'Thiết kế vụ án, dùng agent biên kịch, duyệt bản nháp'),
 (N'QuanTri',   N'Quản lý tài khoản, cấu hình AI, xem nhật ký agent');

-- Mặc định: Ollama chạy cục bộ (miễn phí). Có thể chuyển từng agent sang
-- Claude API (NhaCungCap = 'Claude', vd Model = 'claude-haiku-5-5').
INSERT INTO CauHinhAI (LoaiAgent, NhaCungCap, Model, MaxTokens, SoLuotToiDaMoiNgay, ThoiGianChoGiay) VALUES
 ('NPC',      'Ollama', 'qwen3:8b',  1024, 300,  60),
 ('TroLy',    'Ollama', 'qwen3:8b',  1024,  30,  60),
 ('ThamPhan', 'Ollama', 'qwen3:8b',  2048,  20, 120),
 ('BienKich', 'Ollama', 'qwen3:8b', 16000,  10, 300);

INSERT INTO CauTraLoiDuPhong (MaNhanVat, TinhHuong, NoiDung) VALUES
 (NULL, 'MatKetNoi', N'(Nhân vật im lặng, nhìn ra cửa sổ) ... Tôi cần một chút thời gian để suy nghĩ.'),
 (NULL, 'KhongBiet', N'Tôi không biết gì về chuyện đó cả, thưa thám tử.');
GO

/* ---------- 9. Lịch sử migration (EF Core) ----------
   Script này tương đương MỌI migration liệt kê dưới đây, nên ghi sẵn để ứng dụng không chạy lại chúng.
   Thêm migration mới (HoSoMat.DAL/Migrations) thì sửa script cho khớp VÀ thêm một dòng vào đây. */
CREATE TABLE __EFMigrationsHistory (
    MigrationId    NVARCHAR(150) NOT NULL CONSTRAINT PK___EFMigrationsHistory PRIMARY KEY,
    ProductVersion NVARCHAR(32)  NOT NULL
);
INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES
 (N'20261214190028_KhoiTao',             N'8.0.34'),
 (N'20261215041522_GhiChuVaGoiYDaNhan', N'8.0.34'),
 (N'20261216070825_LuotDangChoiDuyNhat', N'10.0.16');
GO
