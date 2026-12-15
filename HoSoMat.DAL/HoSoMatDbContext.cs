using HoSoMat.DAL.Configurations;
using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace HoSoMat.DAL;

/// <summary>
/// DbContext của CSDL HoSoMatDB: 20 bảng + view vw_BangXepHang.
/// Mô hình được cấu hình bằng Fluent API (thư mục Configurations/) để khớp database/schema.sql.
/// </summary>
public class HoSoMatDbContext : DbContext
{
    public HoSoMatDbContext(DbContextOptions<HoSoMatDbContext> options) : base(options) { }

    // ---------- 1. Tài khoản & phân quyền ----------
    public DbSet<VaiTro> VaiTros => Set<VaiTro>();
    public DbSet<TaiKhoan> TaiKhoans => Set<TaiKhoan>();

    // ---------- 2. Nội dung vụ án ----------
    public DbSet<VuAn> VuAns => Set<VuAn>();
    public DbSet<DiaDiem> DiaDiems => Set<DiaDiem>();
    public DbSet<NhanVat> NhanVats => Set<NhanVat>();
    public DbSet<ManhMoi> ManhMois => Set<ManhMoi>();
    public DbSet<BiMat> BiMats => Set<BiMat>();
    public DbSet<KyUc> KyUcs => Set<KyUc>();
    public DbSet<DongThoiGian> DongThoiGians => Set<DongThoiGian>();
    public DbSet<CauTraLoiDuPhong> CauTraLoiDuPhongs => Set<CauTraLoiDuPhong>();

    // ---------- 3. Lượt chơi ----------
    public DbSet<LuotChoi> LuotChois => Set<LuotChoi>();
    public DbSet<PhienThamVan> PhienThamVans => Set<PhienThamVan>();
    public DbSet<TinNhan> TinNhans => Set<TinNhan>();
    public DbSet<ManhMoiDaThu> ManhMoiDaThus => Set<ManhMoiDaThu>();
    public DbSet<ThaiDoNPC> ThaiDoNPCs => Set<ThaiDoNPC>();
    public DbSet<KetLuan> KetLuans => Set<KetLuan>();
    public DbSet<GoiYDaNhan> GoiYDaNhans => Set<GoiYDaNhan>();

    // ---------- 4. AI ----------
    public DbSet<BanNhapVuAn> BanNhapVuAns => Set<BanNhapVuAn>();
    public DbSet<CauHinhAI> CauHinhAIs => Set<CauHinhAI>();
    public DbSet<AgentLog> AgentLogs => Set<AgentLog>();

    // ---------- 5. View ----------
    /// <summary>View vw_BangXepHang (chỉ đọc, không khóa).</summary>
    public DbSet<BangXepHang> BangXepHangs => Set<BangXepHang>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Mặc định EF tự tạo một chỉ mục cho MỌI khóa ngoại; schema.sql chỉ có các chỉ mục IX_* liệt kê sẵn.
        // Tắt quy ước này để CSDL tạo bằng migration giống hệt CSDL tạo bằng script.
        configurationBuilder.Conventions.Remove(typeof(ForeignKeyIndexConvention));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Kiểu/hàm đặc thù SQL Server chỉ áp khi chạy trên SQL Server (SQLite dùng khi kiểm thử).
        var laSqlServer = Database.IsSqlServer();

        modelBuilder.ApplyConfiguration(new VaiTroConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new TaiKhoanConfiguration(laSqlServer));

        modelBuilder.ApplyConfiguration(new VuAnConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new DiaDiemConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new NhanVatConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new ManhMoiConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new BiMatConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new KyUcConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new DongThoiGianConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new CauTraLoiDuPhongConfiguration(laSqlServer));

        modelBuilder.ApplyConfiguration(new LuotChoiConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new PhienThamVanConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new TinNhanConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new ManhMoiDaThuConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new ThaiDoNPCConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new KetLuanConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new GoiYDaNhanConfiguration(laSqlServer));

        modelBuilder.ApplyConfiguration(new BanNhapVuAnConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new CauHinhAIConfiguration(laSqlServer));
        modelBuilder.ApplyConfiguration(new AgentLogConfiguration(laSqlServer));

        modelBuilder.ApplyConfiguration(new BangXepHangConfiguration(laSqlServer));
    }
}
