using System.Text.RegularExpressions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.BLL.Validators;
using HoSoMat.DAL;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DAL.Seed;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HoSoMat.Tests.TichHop;

/// <summary>
/// Kiểm thử trên SQL Server thật. Chỉ chạy khi đặt HOSOMAT_SQLSERVER (chuỗi kết nối, tài khoản có quyền tạo CSDL).
/// Mỗi test tạo CSDL riêng HoSoMat_KT_&lt;guid&gt; rồi xóa.
/// </summary>
public class SqlServerTests
{
    [FactSqlServer]
    public async Task KhoiTao_TaoLuocDoBangMigrationVaSeed_ChayLaiKhongTrung()
    {
        await using var csdl = new CsdlSqlServer();

        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);
        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);

        await using var db = csdl.CreateDbContext();
        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal((3, 3, 1, 5, 24, 4), (db.VaiTros.Count(), db.TaiKhoans.Count(), db.VuAns.Count(),
            db.NhanVats.Count(), db.KyUcs.Count(), db.CauHinhAIs.Count()));
    }

    [FactSqlServer]
    public async Task KhoiTao_CsdlTaoBangSchemaSql_DaGhiLichSuMigration_NapDuLieuMau()
    {
        await using var csdl = new CsdlSqlServer();
        await csdl.TaoTuScriptAsync();

        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);

        await using var db = csdl.CreateDbContext();
        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal((3, 4, 1), (db.VaiTros.Count(), db.CauHinhAIs.Count(), db.VuAns.Count()));
        await GhiVaDocGhiChuVaGoiYAsync(csdl);   // script khớp mô hình EF ở các cột/bảng mới
    }

    [FactSqlServer]
    public async Task KhoiTao_CsdlTaoBangSchemaSqlCu_GhiBaselineRoiApMigrationSau()
    {
        await using var csdl = new CsdlSqlServer();
        // Như CSDL tạo bằng schema.sql bản cũ: lược đồ của migration đầu tiên, chưa có bảng lịch sử migration.
        await using (var db = csdl.CreateDbContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().First());
            await db.Database.ExecuteSqlRawAsync("DROP TABLE __EFMigrationsHistory");
        }

        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);

        await using var sau = csdl.CreateDbContext();
        Assert.Equal(sau.Database.GetMigrations(), await sau.Database.GetAppliedMigrationsAsync());
        Assert.Equal(1, sau.VuAns.Count());
        await GhiVaDocGhiChuVaGoiYAsync(csdl);
    }

    /// <summary>Ghi rồi đọc lại LuotChoi.GhiChu và GoiYDaNhan (do migration thứ hai thêm).</summary>
    private static async Task GhiVaDocGhiChuVaGoiYAsync(CsdlSqlServer csdl)
    {
        await using (var db = csdl.CreateDbContext())
        {
            var luot = new LuotChoi
            {
                MaTaiKhoan = db.TaiKhoans.Single(t => t.TenDangNhap == "nguoichoi").MaTaiKhoan,
                MaVuAn = db.VuAns.Single().MaVuAn,
                GhiChu = new string('ư', 5000),
            };
            luot.GoiYDaNhans.Add(new GoiYDaNhan { CapDo = 1, NoiDung = "Gợi ý thử.", LaDuPhong = true });
            db.LuotChois.Add(luot);
            await db.SaveChangesAsync();
        }

        await using var doc = csdl.CreateDbContext();
        var daLuu = doc.LuotChois.Include(l => l.GoiYDaNhans).Single();
        Assert.Equal(new string('ư', 5000), daLuu.GhiChu);
        Assert.Equal(("Gợi ý thử.", true), (daLuu.GoiYDaNhans.Single().NoiDung, daLuu.GoiYDaNhans.Single().LaDuPhong));
    }

    [FactSqlServer]
    public async Task ThuTucKiemTraHanMucAI_DemLuotGoiMoHinhTrongNgay()
    {
        await using var csdl = new CsdlSqlServer();
        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);
        var uowFactory = new UnitOfWorkFactory(csdl);
        int maNguoiChoi;
        await using (var db = csdl.CreateDbContext())
        {
            maNguoiChoi = db.TaiKhoans.Single(t => t.TenDangNhap == "nguoichoi").MaTaiKhoan;
            db.CauHinhAIs.Single(c => c.LoaiAgent == LoaiAgent.NPC).SoLuotToiDaMoiNgay = 2;
            db.AgentLogs.Add(Log(null));
            db.AgentLogs.Add(Log("xem_so_tay"));
            // Lùi 2 ngày để không phụ thuộc chênh lệch múi giờ giữa máy chạy test và máy chủ SQL.
            db.AgentLogs.Add(Log(null, DateTime.Today.AddDays(-2)));
            await db.SaveChangesAsync();
        }
        var nhatKy = new NhatKyAgentService(uowFactory);

        Assert.True(await nhatKy.ConLuotAsync(maNguoiChoi, LoaiAgent.NPC));
        await nhatKy.GhiAsync(new GhiNhatKyDTO { LoaiAgent = LoaiAgent.NPC, MaTaiKhoan = maNguoiChoi, Model = "m" });
        Assert.False(await nhatKy.ConLuotAsync(maNguoiChoi, LoaiAgent.NPC));
        Assert.False(await nhatKy.ConLuotAsync(maNguoiChoi, "KhongCo"));

        AgentLog Log(string? tenTool, DateTime? thoiDiem = null) => new()
        {
            LoaiAgent = LoaiAgent.NPC,
            MaTaiKhoan = maNguoiChoi,
            Model = "m",
            TenTool = tenTool,
            ThoiDiem = thoiDiem ?? DateTime.Now
        };
    }

    [FactSqlServer]
    public async Task ViewBangXepHang_TongHopDiem()
    {
        await using var csdl = new CsdlSqlServer();
        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);
        await using (var db = csdl.CreateDbContext())
        {
            var ma = db.TaiKhoans.Single(t => t.TenDangNhap == "nguoichoi").MaTaiKhoan;
            var maVuAn = db.VuAns.Single().MaVuAn;
            var moc = new DateTime(2026, 12, 1, 8, 0, 0);
            db.LuotChois.Add(new LuotChoi { MaTaiKhoan = ma, MaVuAn = maVuAn, TrangThai = "Thua", Diem = 100, KetThuc = moc.AddHours(2) });
            db.LuotChois.Add(new LuotChoi { MaTaiKhoan = ma, MaVuAn = maVuAn, TrangThai = "Thang", Diem = 900, KetThuc = moc.AddHours(1) });
            // Lượt chơi thử của tác giả không được tính.
            var bienKich = db.TaiKhoans.Single(x => x.TenDangNhap == "bienkich").MaTaiKhoan;
            db.LuotChois.Add(new LuotChoi { MaTaiKhoan = bienKich, MaVuAn = maVuAn, TrangThai = "Thang", Diem = 1000, KetThuc = moc });
            await db.SaveChangesAsync();
        }
        await using var uow = new UnitOfWorkFactory(csdl).Tao();

        var dong = (await uow.BangXepHang.LayAsync()).Single();

        Assert.Equal((900, 1, 2), (dong.TongDiem, dong.SoVuDaPha, dong.SoLuotChoi));
    }

    [FactSqlServer]
    public async Task CapNhatCoDieuKien_DangNhapGoiYKetThucLuot()
    {
        await using var csdl = new CsdlSqlServer();
        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);
        var uowFactory = new UnitOfWorkFactory(csdl);

        // Đăng nhập: bộ đếm tăng bằng UPDATE ... CASE; lần thứ 5 khóa tạm, kể cả với mật khẩu đúng sau đó.
        var auth = new AuthService(uowFactory, new PhienLamViec(), new GioiHanDangNhap());
        for (var i = 1; i < LuatChoi.SoLanSaiMatKhauToiDa; i++)
            await Assert.ThrowsAsync<NghiepVuException>(() => auth.DangNhapAsync("nguoichoi", "sai-mat-khau"));
        var lan5 = await Assert.ThrowsAsync<NghiepVuException>(() => auth.DangNhapAsync("nguoichoi", "sai-mat-khau"));
        Assert.Contains("tạm khóa", lan5.Message);
        await Assert.ThrowsAsync<NghiepVuException>(() => auth.DangNhapAsync("nguoichoi", DuLieuMau.MatKhauNguoiChoi));
        await auth.DangNhapAsync("bienkich", DuLieuMau.MatKhauBienKich);

        // Gợi ý và kết thúc lượt: so khớp rồi ghi trong cùng một lệnh UPDATE.
        int maLuot;
        await using (var db = csdl.CreateDbContext())
        {
            Assert.NotNull(db.TaiKhoans.Single(t => t.TenDangNhap == "nguoichoi").KhoaDen);
            Assert.NotNull(db.TaiKhoans.Single(t => t.TenDangNhap == "bienkich").LanDangNhapCuoi);
            var luot = new LuotChoi
            {
                MaTaiKhoan = db.TaiKhoans.Single(t => t.TenDangNhap == "nguoichoi").MaTaiKhoan,
                MaVuAn = db.VuAns.Single().MaVuAn,
            };
            db.LuotChois.Add(luot);
            await db.SaveChangesAsync();
            maLuot = luot.MaLuotChoi;
        }
        await using var uow = uowFactory.Tao();

        Assert.True(await uow.LuotChoi.TangSoGoiYAsync(maLuot, 0));
        Assert.False(await uow.LuotChoi.TangSoGoiYAsync(maLuot, 0));
        Assert.True(await uow.LuotChoi.KetThucAsync(maLuot, TrangThaiLuotChoi.Thang, DateTime.Now, 700));
        Assert.False(await uow.LuotChoi.KetThucAsync(maLuot, TrangThaiLuotChoi.Bo, DateTime.Now, null));
    }

    [FactSqlServer]
    public async Task XoaVuAn_GoLienKetVongHungThuTrongGiaoDich()
    {
        await using var csdl = new CsdlSqlServer();
        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);
        var phien = new PhienLamViec();
        int maVuAn;
        await using (var db = csdl.CreateDbContext())
        {
            var bienKich = db.TaiKhoans.Single(t => t.TenDangNhap == "bienkich");
            phien.DatNguoiDung(new TaiKhoanDTO { MaTaiKhoan = bienKich.MaTaiKhoan, TenVaiTro = VaiTroTen.BienKich });
            maVuAn = db.VuAns.Single().MaVuAn;
        }

        await new CaseService(new UnitOfWorkFactory(csdl), phien, new CaseValidator()).XoaVuAnAsync(maVuAn);

        await using var sau = csdl.CreateDbContext();
        Assert.Equal((0, 0, 0), (sau.VuAns.Count(), sau.NhanVats.Count(), sau.ManhMois.Count()));
    }

    /// <summary>CSDL tạm tên ngẫu nhiên; DisposeAsync xóa đúng CSDL đó.</summary>
    private sealed class CsdlSqlServer : IDbContextFactory<HoSoMatDbContext>, IAsyncDisposable
    {
        private const string TienTo = "HoSoMat_KT_";
        private readonly string _ten = TienTo + Guid.NewGuid().ToString("N");
        private readonly string _chuoiGoc =
            Environment.GetEnvironmentVariable(FactSqlServerAttribute.BienMoiTruong)!;

        private string ChuoiKetNoi(string csdl)
            => new SqlConnectionStringBuilder(_chuoiGoc) { InitialCatalog = csdl, Pooling = false }.ConnectionString;

        public HoSoMatDbContext CreateDbContext()
            => new(new DbContextOptionsBuilder<HoSoMatDbContext>().UseSqlServer(ChuoiKetNoi(_ten)).Options);

        /// <summary>Tạo CSDL bằng database/schema.sql (bỏ lô CREATE DATABASE / USE của script).</summary>
        public async Task TaoTuScriptAsync()
        {
            var thuMuc = new DirectoryInfo(AppContext.BaseDirectory);
            while (thuMuc is not null && !File.Exists(Path.Combine(thuMuc.FullName, "database", "schema.sql")))
                thuMuc = thuMuc.Parent;
            Assert.NotNull(thuMuc);
            var script = await File.ReadAllTextAsync(Path.Combine(thuMuc.FullName, "database", "schema.sql"));

            await ChayAsync("master", $"CREATE DATABASE [{_ten}]");
            var cacLo = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)
                .Where(lo => !string.IsNullOrWhiteSpace(lo) && !lo.Contains("HoSoMatDB"));
            await ChayAsync(_ten, cacLo.ToArray());
        }

        private async Task ChayAsync(string csdl, params string[] cacLenh)
        {
            await using var ketNoi = new SqlConnection(ChuoiKetNoi(csdl));
            await ketNoi.OpenAsync();
            foreach (var lenh in cacLenh)
            {
                await using var cmd = new SqlCommand(lenh, ketNoi);
                await cmd.ExecuteNonQueryAsync();
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (!_ten.StartsWith(TienTo, StringComparison.Ordinal)) return;
            await using var db = CreateDbContext();
            await db.Database.EnsureDeletedAsync();
        }
    }
}
