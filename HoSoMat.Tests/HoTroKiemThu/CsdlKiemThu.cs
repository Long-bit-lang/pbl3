using HoSoMat.DAL;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HoSoMat.Tests.HoTroKiemThu;

/// <summary>Mã (khóa chính) của dữ liệu mẫu – giống nhau ở mọi CSDL sao chép từ CSDL mẫu.</summary>
public sealed record MaMau(
    int QuanTri, int BienKich, int NguoiChoi, int VuAn,
    int Khai, int Hanh, int Quan, int Loc, int Trang,
    int M1, int M2, int M3, int M4, int M5,
    int ThuPhong, int PhongQuanGia, int HanhLangSau, int PhongKhach, int NhaBep);

/// <summary>
/// CSDL SQLite trong bộ nhớ, mọi DbContext dùng chung một kết nối đang mở.
/// Dữ liệu mẫu chỉ nạp MỘT lần (BCrypt chậm) rồi sao chép sang CSDL riêng của từng test.
/// </summary>
public sealed class CsdlKiemThu : IDisposable
{
    public const string MatKhauThu = "MatKhau@123";
    private const string ChuoiKetNoi = "Data Source=:memory:;Foreign Keys=True;Pooling=False";

    private static readonly Lazy<string> BamSan = new(() => BCrypt.Net.BCrypt.HashPassword(MatKhauThu, 11));
    private static readonly Lazy<SqliteConnection> CsdlMau = new(TaoCsdlMau);
    private static readonly Lazy<MaMau> MaDuLieuMau = new(DocMaMau);
    private static readonly object KhoaSaoChep = new();

    private readonly SqliteConnection _ketNoi;

    private CsdlKiemThu(SqliteConnection ketNoi)
    {
        _ketNoi = ketNoi;
        Factory = new FactorySqlite(ketNoi);
        UowFactory = new UnitOfWorkFactory(Factory);
    }

    public IDbContextFactory<HoSoMatDbContext> Factory { get; }
    public IUnitOfWorkFactory UowFactory { get; }

    /// <summary>Chuỗi băm BCrypt (cost 11) của <see cref="MatKhauThu"/>, tính một lần.</summary>
    public static string MatKhauBam => BamSan.Value;

    public static MaMau Ma => MaDuLieuMau.Value;

    /// <summary>CSDL đã có lược đồ, view và toàn bộ dữ liệu mẫu.</summary>
    public static CsdlKiemThu CoDuLieuMau()
    {
        var ketNoi = MoKetNoi();
        lock (KhoaSaoChep) CsdlMau.Value.BackupDatabase(ketNoi);
        return new CsdlKiemThu(ketNoi);
    }

    /// <summary>CSDL chưa có gì (chưa tạo lược đồ).</summary>
    public static CsdlKiemThu Trong() => new(MoKetNoi());

    public HoSoMatDbContext TaoDb() => Factory.CreateDbContext();

    /// <summary>UoW trên cùng CSDL, mỗi DbContext gắn thêm bộ chặn EF (vd giả lập yêu cầu khác ghi chen vào).</summary>
    public IUnitOfWorkFactory TaoUowFactory(params IInterceptor[] boChan) => new UnitOfWorkFactory(new FactorySqlite(_ketNoi, boChan));

    public void ChayLenh(string sql)
    {
        using var db = TaoDb();
        db.Database.ExecuteSqlRaw(sql);
    }

    public T Doc<T>(Func<HoSoMatDbContext, T> truyVan)
    {
        using var db = TaoDb();
        return truyVan(db);
    }

    public void Sua(Action<HoSoMatDbContext> thaoTac)
    {
        using var db = TaoDb();
        thaoTac(db);
        db.SaveChanges();
    }

    // ---------- Tạo nhanh dữ liệu ----------

    public int ThemTaiKhoan(string tenDangNhap, string tenVaiTro = VaiTroTen.NguoiChoi, bool trangThai = true,
        string? email = null, string? hoTen = null)
    {
        using var db = TaoDb();
        var taiKhoan = new TaiKhoan
        {
            TenDangNhap = tenDangNhap,
            MatKhauHash = MatKhauBam,
            HoTen = hoTen ?? tenDangNhap,
            Email = email,
            MaVaiTro = db.VaiTros.Single(v => v.TenVaiTro == tenVaiTro).MaVaiTro,
            TrangThai = trangThai
        };
        db.TaiKhoans.Add(taiKhoan);
        db.SaveChanges();
        return taiKhoan.MaTaiKhoan;
    }

    public int ThemLuotChoi(int maTaiKhoan, int maVuAn, string trangThai = TrangThaiLuotChoi.DangChoi,
        int? diem = null, DateTime? batDau = null, byte soGoiY = 0, DateTime? ketThuc = null)
    {
        using var db = TaoDb();
        var luot = new LuotChoi
        {
            MaTaiKhoan = maTaiKhoan,
            MaVuAn = maVuAn,
            TrangThai = trangThai,
            Diem = diem,
            BatDau = batDau ?? DateTime.Now,
            KetThuc = ketThuc,
            SoGoiYDaDung = soGoiY
        };
        db.LuotChois.Add(luot);
        db.SaveChanges();
        return luot.MaLuotChoi;
    }

    /// <summary>Thêm một vụ án rỗng (chỉ đủ cột bắt buộc) do <paramref name="maNguoiTao"/> tạo.</summary>
    public int ThemVuAn(int maNguoiTao, string ten = "Vụ án thử")
    {
        using var db = TaoDb();
        var vuAn = new VuAn { TenVuAn = ten, TomTat = "Tóm tắt.", BoiCanh = "Bối cảnh.", MaNguoiTao = maNguoiTao };
        db.VuAns.Add(vuAn);
        db.SaveChanges();
        return vuAn.MaVuAn;
    }

    public void ThemManhMoiDaThu(int maLuotChoi, params int[] maManhMois)
        => Sua(db => db.ManhMoiDaThus.AddRange(maManhMois.Select(ma => new ManhMoiDaThu
        {
            MaLuotChoi = maLuotChoi,
            MaManhMoi = ma,
            NguonThu = NguonThuManhMoi.KhamPha
        })));

    public void ThemAgentLog(int maTaiKhoan, string loaiAgent, int soDong = 1, string? tenTool = null,
        DateTime? thoiDiem = null, bool coLoi = false, int? tokenVao = null, int? tokenRa = null,
        string model = "qwen3:8b", string? ketQua = null)
        => Sua(db =>
        {
            for (var i = 0; i < soDong; i++)
                db.AgentLogs.Add(new AgentLog
                {
                    MaTaiKhoan = maTaiKhoan,
                    LoaiAgent = loaiAgent,
                    Model = model,
                    TenTool = tenTool,
                    KetQua = ketQua,
                    CoLoi = coLoi,
                    TokenVao = tokenVao,
                    TokenRa = tokenRa,
                    ThoiDiem = thoiDiem ?? DateTime.Now
                });
        });

    public void Dispose() => _ketNoi.Dispose();

    private static SqliteConnection MoKetNoi()
    {
        var ketNoi = new SqliteConnection(ChuoiKetNoi);
        ketNoi.Open();
        return ketNoi;
    }

    private static SqliteConnection TaoCsdlMau()
    {
        var ketNoi = MoKetNoi();
        // Task.Run: tránh khóa chết với SynchronizationContext của xUnit.
        Task.Run(() => HoSoMatDbInitializer.KhoiTaoAsync(new FactorySqlite(ketNoi))).GetAwaiter().GetResult();
        return ketNoi;
    }

    private static MaMau DocMaMau()
    {
        using var csdl = CoDuLieuMau();
        using var db = csdl.TaoDb();
        int Tk(string ten) => db.TaiKhoans.Single(t => t.TenDangNhap == ten).MaTaiKhoan;
        int Nv(string ten) => db.NhanVats.Single(n => n.HoTen == ten).MaNhanVat;
        int Mm(string ten) => db.ManhMois.Single(m => m.TenManhMoi == ten).MaManhMoi;
        int Dd(string ten) => db.DiaDiems.Single(d => d.TenDiaDiem == ten).MaDiaDiem;
        return new MaMau(
            Tk("quantri"), Tk("bienkich"), Tk("nguoichoi"), db.VuAns.Single().MaVuAn,
            Nv("Trần Đình Khải"), Nv("Lê Thị Hạnh"), Nv("Trần Minh Quân"), Nv("Phạm Văn Lộc"), Nv("Nguyễn Thu Trang"),
            Mm("Tách trà còn cặn thuốc ngủ"), Mm("Biên nhận chuyển tiền từ công ty gốm đối thủ"),
            Mm("Lời khai của Trang về khay trà lúc 21h15"), Mm("Két sắt mở, thiếu một xấp tiền"),
            Mm("Dấu giày dính bùn ở cửa sau"),
            Dd("Thư phòng"), Dd("Phòng quản gia"), Dd("Hành lang sau"), Dd("Phòng khách"), Dd("Nhà bếp"));
    }

    private sealed class FactorySqlite : IDbContextFactory<HoSoMatDbContext>
    {
        private readonly DbContextOptions<HoSoMatDbContext> _tuyChon;

        public FactorySqlite(SqliteConnection ketNoi, params IInterceptor[] boChan)
            => _tuyChon = new DbContextOptionsBuilder<HoSoMatDbContext>().UseSqlite(ketNoi).AddInterceptors(boChan).Options;

        public HoSoMatDbContext CreateDbContext() => new(_tuyChon);
    }
}
