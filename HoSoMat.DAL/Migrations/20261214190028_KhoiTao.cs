using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoSoMat.DAL.Migrations
{
    /// <inheritdoc />
    public partial class KhoiTao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CauHinhAI",
                columns: table => new
                {
                    MaCauHinh = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LoaiAgent = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    NhaCungCap = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Ollama"),
                    Model = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false, defaultValue: "qwen3:8b"),
                    MaxTokens = table.Column<int>(type: "int", nullable: false, defaultValue: 1024),
                    SoLuotToiDaMoiNgay = table.Column<int>(type: "int", nullable: false, defaultValue: 200),
                    ThoiGianChoGiay = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    BatAI = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    NgayCapNhat = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CauHinhAI", x => x.MaCauHinh);
                    table.CheckConstraint("CK_CauHinhAI_LoaiAgent", "LoaiAgent IN ('NPC','TroLy','ThamPhan','BienKich')");
                    table.CheckConstraint("CK_CauHinhAI_NhaCungCap", "NhaCungCap IN ('Ollama','Claude')");
                    table.CheckConstraint("CK_CauHinhAI_ThoiGianChoGiay", "ThoiGianChoGiay BETWEEN 5 AND 600");
                });

            migrationBuilder.CreateTable(
                name: "VaiTro",
                columns: table => new
                {
                    MaVaiTro = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenVaiTro = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MoTa = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VaiTro", x => x.MaVaiTro);
                });

            migrationBuilder.CreateTable(
                name: "TaiKhoan",
                columns: table => new
                {
                    MaTaiKhoan = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenDangNhap = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    MatKhauHash = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    HoTen = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    MaVaiTro = table.Column<int>(type: "int", nullable: false),
                    TrangThai = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SoLanSaiMatKhau = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    KhoaDen = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()"),
                    LanDangNhapCuoi = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaiKhoan", x => x.MaTaiKhoan);
                    table.ForeignKey(
                        name: "FK_TaiKhoan_VaiTro_MaVaiTro",
                        column: x => x.MaVaiTro,
                        principalTable: "VaiTro",
                        principalColumn: "MaVaiTro",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AgentLog",
                columns: table => new
                {
                    MaLog = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LoaiAgent = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    MaTaiKhoan = table.Column<int>(type: "int", nullable: false),
                    MaLuotChoi = table.Column<int>(type: "int", nullable: true),
                    Model = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    TenTool = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    DauVao = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    KetQua = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TokenVao = table.Column<int>(type: "int", nullable: true),
                    TokenRa = table.Column<int>(type: "int", nullable: true),
                    ThoiGianMs = table.Column<int>(type: "int", nullable: true),
                    CoLoi = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ThoiDiem = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentLog", x => x.MaLog);
                    table.ForeignKey(
                        name: "FK_AgentLog_TaiKhoan_MaTaiKhoan",
                        column: x => x.MaTaiKhoan,
                        principalTable: "TaiKhoan",
                        principalColumn: "MaTaiKhoan",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BanNhapVuAn",
                columns: table => new
                {
                    MaBanNhap = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNguoiYeuCau = table.Column<int>(type: "int", nullable: false),
                    YeuCauDauVao = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NoiDungJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    KetQuaKiemTra = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TrangThai = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "ChoDuyet"),
                    MaNguoiDuyet = table.Column<int>(type: "int", nullable: true),
                    GhiChuDuyet = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MaVuAnTao = table.Column<int>(type: "int", nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()"),
                    NgayDuyet = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BanNhapVuAn", x => x.MaBanNhap);
                    table.CheckConstraint("CK_BanNhapVuAn_NoiDungJson", "ISJSON(NoiDungJson) = 1");
                    table.CheckConstraint("CK_BanNhapVuAn_TrangThai", "TrangThai IN ('ChoDuyet','DaDuyet','TuChoi')");
                    table.ForeignKey(
                        name: "FK_BanNhapVuAn_TaiKhoan_MaNguoiDuyet",
                        column: x => x.MaNguoiDuyet,
                        principalTable: "TaiKhoan",
                        principalColumn: "MaTaiKhoan",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BanNhapVuAn_TaiKhoan_MaNguoiYeuCau",
                        column: x => x.MaNguoiYeuCau,
                        principalTable: "TaiKhoan",
                        principalColumn: "MaTaiKhoan",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BiMat",
                columns: table => new
                {
                    MaBiMat = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNhanVat = table.Column<int>(type: "int", nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MucDo = table.Column<byte>(type: "tinyint", nullable: false),
                    MaManhMoiMoKhoa = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BiMat", x => x.MaBiMat);
                    table.CheckConstraint("CK_BiMat_MucDo", "MucDo BETWEEN 1 AND 3");
                });

            migrationBuilder.CreateTable(
                name: "CauTraLoiDuPhong",
                columns: table => new
                {
                    MaCau = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNhanVat = table.Column<int>(type: "int", nullable: true),
                    TinhHuong = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CauTraLoiDuPhong", x => x.MaCau);
                });

            migrationBuilder.CreateTable(
                name: "DiaDiem",
                columns: table => new
                {
                    MaDiaDiem = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaVuAn = table.Column<int>(type: "int", nullable: false),
                    TenDiaDiem = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MoTa = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    HinhAnh = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiaDiem", x => x.MaDiaDiem);
                });

            migrationBuilder.CreateTable(
                name: "DongThoiGian",
                columns: table => new
                {
                    MaSuKien = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaVuAn = table.Column<int>(type: "int", nullable: false),
                    ThoiDiem = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    MoTa = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    MaNhanVat = table.Column<int>(type: "int", nullable: true),
                    MaDiaDiem = table.Column<int>(type: "int", nullable: true),
                    LaSuThat = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DongThoiGian", x => x.MaSuKien);
                    table.ForeignKey(
                        name: "FK_DongThoiGian_DiaDiem_MaDiaDiem",
                        column: x => x.MaDiaDiem,
                        principalTable: "DiaDiem",
                        principalColumn: "MaDiaDiem",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "KetLuan",
                columns: table => new
                {
                    MaKetLuan = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaLuotChoi = table.Column<int>(type: "int", nullable: false),
                    MaNhanVatBiBuocToi = table.Column<int>(type: "int", nullable: false),
                    LapLuan = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DungHungThu = table.Column<bool>(type: "bit", nullable: false),
                    DiemLapLuan = table.Column<byte>(type: "tinyint", nullable: true),
                    NhanXetAI = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ThoiGian = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KetLuan", x => x.MaKetLuan);
                    table.CheckConstraint("CK_KetLuan_DiemLapLuan", "DiemLapLuan BETWEEN 0 AND 100");
                });

            migrationBuilder.CreateTable(
                name: "KyUc",
                columns: table => new
                {
                    MaKyUc = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNhanVat = table.Column<int>(type: "int", nullable: false),
                    ChuDe = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LaSuThat = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MaManhMoiDieuKien = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KyUc", x => x.MaKyUc);
                });

            migrationBuilder.CreateTable(
                name: "LuotChoi",
                columns: table => new
                {
                    MaLuotChoi = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaTaiKhoan = table.Column<int>(type: "int", nullable: false),
                    MaVuAn = table.Column<int>(type: "int", nullable: false),
                    BatDau = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()"),
                    KetThuc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TrangThai = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "DangChoi"),
                    SoGoiYDaDung = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    Diem = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LuotChoi", x => x.MaLuotChoi);
                    table.CheckConstraint("CK_LuotChoi_TrangThai", "TrangThai IN ('DangChoi','Thang','Thua','Bo')");
                    table.ForeignKey(
                        name: "FK_LuotChoi_TaiKhoan_MaTaiKhoan",
                        column: x => x.MaTaiKhoan,
                        principalTable: "TaiKhoan",
                        principalColumn: "MaTaiKhoan",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ManhMoi",
                columns: table => new
                {
                    MaManhMoi = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaVuAn = table.Column<int>(type: "int", nullable: false),
                    TenManhMoi = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    MoTa = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Loai = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    MaDiaDiem = table.Column<int>(type: "int", nullable: true),
                    MaNhanVatNguon = table.Column<int>(type: "int", nullable: true),
                    LaBatBuoc = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManhMoi", x => x.MaManhMoi);
                    table.CheckConstraint("CK_ManhMoi_Loai", "Loai IN ('VatChung','LoiKhai','TaiLieu')");
                    table.CheckConstraint("CK_ManhMoi_Nguon", "MaDiaDiem IS NOT NULL OR MaNhanVatNguon IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ManhMoi_DiaDiem_MaDiaDiem",
                        column: x => x.MaDiaDiem,
                        principalTable: "DiaDiem",
                        principalColumn: "MaDiaDiem",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ManhMoiDaThu",
                columns: table => new
                {
                    MaLuotChoi = table.Column<int>(type: "int", nullable: false),
                    MaManhMoi = table.Column<int>(type: "int", nullable: false),
                    NguonThu = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    ThoiGian = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManhMoiDaThu", x => new { x.MaLuotChoi, x.MaManhMoi });
                    table.CheckConstraint("CK_ManhMoiDaThu_NguonThu", "NguonThu IN ('KhamPha','ThamVan','GoiY')");
                    table.ForeignKey(
                        name: "FK_ManhMoiDaThu_LuotChoi_MaLuotChoi",
                        column: x => x.MaLuotChoi,
                        principalTable: "LuotChoi",
                        principalColumn: "MaLuotChoi",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManhMoiDaThu_ManhMoi_MaManhMoi",
                        column: x => x.MaManhMoi,
                        principalTable: "ManhMoi",
                        principalColumn: "MaManhMoi",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NhanVat",
                columns: table => new
                {
                    MaNhanVat = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaVuAn = table.Column<int>(type: "int", nullable: false),
                    HoTen = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tuoi = table.Column<byte>(type: "tinyint", nullable: true),
                    NgheNghiep = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    QuanHeNanNhan = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TinhCach = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CachNoiChuyen = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LaNanNhan = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HinhAnh = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NhanVat", x => x.MaNhanVat);
                });

            migrationBuilder.CreateTable(
                name: "PhienThamVan",
                columns: table => new
                {
                    MaPhien = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaLuotChoi = table.Column<int>(type: "int", nullable: false),
                    MaNhanVat = table.Column<int>(type: "int", nullable: false),
                    BatDau = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()"),
                    KetThuc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhienThamVan", x => x.MaPhien);
                    table.ForeignKey(
                        name: "FK_PhienThamVan_LuotChoi_MaLuotChoi",
                        column: x => x.MaLuotChoi,
                        principalTable: "LuotChoi",
                        principalColumn: "MaLuotChoi",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhienThamVan_NhanVat_MaNhanVat",
                        column: x => x.MaNhanVat,
                        principalTable: "NhanVat",
                        principalColumn: "MaNhanVat",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ThaiDoNPC",
                columns: table => new
                {
                    MaLuotChoi = table.Column<int>(type: "int", nullable: false),
                    MaNhanVat = table.Column<int>(type: "int", nullable: false),
                    DoTinTuong = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)50),
                    DoCangThang = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)20),
                    CapNhatLuc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ThaiDoNPC", x => new { x.MaLuotChoi, x.MaNhanVat });
                    table.CheckConstraint("CK_ThaiDoNPC_DoCangThang", "DoCangThang BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_ThaiDoNPC_DoTinTuong", "DoTinTuong BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_ThaiDoNPC_LuotChoi_MaLuotChoi",
                        column: x => x.MaLuotChoi,
                        principalTable: "LuotChoi",
                        principalColumn: "MaLuotChoi",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ThaiDoNPC_NhanVat_MaNhanVat",
                        column: x => x.MaNhanVat,
                        principalTable: "NhanVat",
                        principalColumn: "MaNhanVat",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VuAn",
                columns: table => new
                {
                    MaVuAn = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenVuAn = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    TomTat = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    BoiCanh = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DoKho = table.Column<byte>(type: "tinyint", nullable: false),
                    MaHungThu = table.Column<int>(type: "int", nullable: true),
                    DongCo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TrangThai = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Nhap"),
                    MaNguoiTao = table.Column<int>(type: "int", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VuAn", x => x.MaVuAn);
                    table.CheckConstraint("CK_VuAn_DoKho", "DoKho BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_VuAn_TrangThai", "TrangThai IN ('Nhap','XuatBan','An')");
                    table.ForeignKey(
                        name: "FK_VuAn_HungThu",
                        column: x => x.MaHungThu,
                        principalTable: "NhanVat",
                        principalColumn: "MaNhanVat",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VuAn_TaiKhoan_MaNguoiTao",
                        column: x => x.MaNguoiTao,
                        principalTable: "TaiKhoan",
                        principalColumn: "MaTaiKhoan",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TinNhan",
                columns: table => new
                {
                    MaTinNhan = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhien = table.Column<int>(type: "int", nullable: false),
                    NguoiGui = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MaManhMoiDinhKem = table.Column<int>(type: "int", nullable: true),
                    ThoiGian = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TinNhan", x => x.MaTinNhan);
                    table.CheckConstraint("CK_TinNhan_NguoiGui", "NguoiGui IN ('NguoiChoi','NPC')");
                    table.ForeignKey(
                        name: "FK_TinNhan_ManhMoi_MaManhMoiDinhKem",
                        column: x => x.MaManhMoiDinhKem,
                        principalTable: "ManhMoi",
                        principalColumn: "MaManhMoi",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TinNhan_PhienThamVan_MaPhien",
                        column: x => x.MaPhien,
                        principalTable: "PhienThamVan",
                        principalColumn: "MaPhien",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AgentLog_TaiKhoan",
                table: "AgentLog",
                columns: new[] { "MaTaiKhoan", "ThoiDiem" });

            migrationBuilder.CreateIndex(
                name: "IX_AgentLog_ThoiDiem",
                table: "AgentLog",
                columns: new[] { "ThoiDiem", "LoaiAgent" });

            migrationBuilder.CreateIndex(
                name: "UQ_CauHinhAI_LoaiAgent",
                table: "CauHinhAI",
                column: "LoaiAgent",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_KetLuan_MaLuotChoi",
                table: "KetLuan",
                column: "MaLuotChoi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KyUc_NhanVat",
                table: "KyUc",
                columns: new[] { "MaNhanVat", "ChuDe" });

            migrationBuilder.CreateIndex(
                name: "IX_LuotChoi_TaiKhoan",
                table: "LuotChoi",
                columns: new[] { "MaTaiKhoan", "TrangThai" });

            migrationBuilder.CreateIndex(
                name: "UQ_TaiKhoan_TenDangNhap",
                table: "TaiKhoan",
                column: "TenDangNhap",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_TaiKhoan_Email",
                table: "TaiKhoan",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TinNhan_Phien",
                table: "TinNhan",
                columns: new[] { "MaPhien", "ThoiGian" });

            migrationBuilder.CreateIndex(
                name: "UQ_VaiTro_TenVaiTro",
                table: "VaiTro",
                column: "TenVaiTro",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AgentLog_LuotChoi_MaLuotChoi",
                table: "AgentLog",
                column: "MaLuotChoi",
                principalTable: "LuotChoi",
                principalColumn: "MaLuotChoi",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BanNhapVuAn_VuAn_MaVuAnTao",
                table: "BanNhapVuAn",
                column: "MaVuAnTao",
                principalTable: "VuAn",
                principalColumn: "MaVuAn",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BiMat_ManhMoi_MaManhMoiMoKhoa",
                table: "BiMat",
                column: "MaManhMoiMoKhoa",
                principalTable: "ManhMoi",
                principalColumn: "MaManhMoi",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BiMat_NhanVat_MaNhanVat",
                table: "BiMat",
                column: "MaNhanVat",
                principalTable: "NhanVat",
                principalColumn: "MaNhanVat",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CauTraLoiDuPhong_NhanVat_MaNhanVat",
                table: "CauTraLoiDuPhong",
                column: "MaNhanVat",
                principalTable: "NhanVat",
                principalColumn: "MaNhanVat",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DiaDiem_VuAn_MaVuAn",
                table: "DiaDiem",
                column: "MaVuAn",
                principalTable: "VuAn",
                principalColumn: "MaVuAn",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DongThoiGian_NhanVat_MaNhanVat",
                table: "DongThoiGian",
                column: "MaNhanVat",
                principalTable: "NhanVat",
                principalColumn: "MaNhanVat",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DongThoiGian_VuAn_MaVuAn",
                table: "DongThoiGian",
                column: "MaVuAn",
                principalTable: "VuAn",
                principalColumn: "MaVuAn",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KetLuan_LuotChoi_MaLuotChoi",
                table: "KetLuan",
                column: "MaLuotChoi",
                principalTable: "LuotChoi",
                principalColumn: "MaLuotChoi",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KetLuan_NhanVat_MaNhanVatBiBuocToi",
                table: "KetLuan",
                column: "MaNhanVatBiBuocToi",
                principalTable: "NhanVat",
                principalColumn: "MaNhanVat",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KyUc_ManhMoi_MaManhMoiDieuKien",
                table: "KyUc",
                column: "MaManhMoiDieuKien",
                principalTable: "ManhMoi",
                principalColumn: "MaManhMoi",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KyUc_NhanVat_MaNhanVat",
                table: "KyUc",
                column: "MaNhanVat",
                principalTable: "NhanVat",
                principalColumn: "MaNhanVat",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LuotChoi_VuAn_MaVuAn",
                table: "LuotChoi",
                column: "MaVuAn",
                principalTable: "VuAn",
                principalColumn: "MaVuAn",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ManhMoi_NhanVat_MaNhanVatNguon",
                table: "ManhMoi",
                column: "MaNhanVatNguon",
                principalTable: "NhanVat",
                principalColumn: "MaNhanVat",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ManhMoi_VuAn_MaVuAn",
                table: "ManhMoi",
                column: "MaVuAn",
                principalTable: "VuAn",
                principalColumn: "MaVuAn",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_NhanVat_VuAn_MaVuAn",
                table: "NhanVat",
                column: "MaVuAn",
                principalTable: "VuAn",
                principalColumn: "MaVuAn",
                onDelete: ReferentialAction.Restrict);

            // View bảng xếp hạng và thủ tục kiểm tra hạn mức AI (y như database/schema.sql)
            migrationBuilder.Sql(SqlScripts.TaoViewBangXepHang);
            migrationBuilder.Sql(SqlScripts.TaoThuTucKiemTraHanMucAI);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlScripts.XoaThuTucKiemTraHanMucAI);
            migrationBuilder.Sql(SqlScripts.XoaViewBangXepHang);

            migrationBuilder.DropForeignKey(
                name: "FK_VuAn_TaiKhoan_MaNguoiTao",
                table: "VuAn");

            migrationBuilder.DropForeignKey(
                name: "FK_NhanVat_VuAn_MaVuAn",
                table: "NhanVat");

            migrationBuilder.DropTable(
                name: "AgentLog");

            migrationBuilder.DropTable(
                name: "BanNhapVuAn");

            migrationBuilder.DropTable(
                name: "BiMat");

            migrationBuilder.DropTable(
                name: "CauHinhAI");

            migrationBuilder.DropTable(
                name: "CauTraLoiDuPhong");

            migrationBuilder.DropTable(
                name: "DongThoiGian");

            migrationBuilder.DropTable(
                name: "KetLuan");

            migrationBuilder.DropTable(
                name: "KyUc");

            migrationBuilder.DropTable(
                name: "ManhMoiDaThu");

            migrationBuilder.DropTable(
                name: "ThaiDoNPC");

            migrationBuilder.DropTable(
                name: "TinNhan");

            migrationBuilder.DropTable(
                name: "ManhMoi");

            migrationBuilder.DropTable(
                name: "PhienThamVan");

            migrationBuilder.DropTable(
                name: "DiaDiem");

            migrationBuilder.DropTable(
                name: "LuotChoi");

            migrationBuilder.DropTable(
                name: "TaiKhoan");

            migrationBuilder.DropTable(
                name: "VaiTro");

            migrationBuilder.DropTable(
                name: "VuAn");

            migrationBuilder.DropTable(
                name: "NhanVat");
        }
    }
}
