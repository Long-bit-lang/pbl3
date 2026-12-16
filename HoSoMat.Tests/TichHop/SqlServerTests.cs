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
/// Kiểm thử trên SQL Server thật. Chỉ chạy khi đặt HOSOMAT_SQLSERVER (chuỗi kết nối, tài khoản có quyền tạo CSDL; các
/// test chờ khóa dòng cần thêm quyền VIEW SERVER STATE). Mỗi test tạo CSDL riêng HoSoMat_KT_&lt;guid&gt; rồi xóa.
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
        await TuChoiLuotDangChoiThuHaiAsync(csdl);   // script có đúng chỉ mục mà lịch sử migration nói là đã có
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
        await TuChoiLuotDangChoiThuHaiAsync(csdl);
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

    /// <summary>
    /// Chỉ mục UX_LuotChoi_DangChoi từ chối lượt DangChoi thứ hai của cùng tài khoản và vụ án, và đúng như mô hình EF:
    /// duy nhất trên (MaTaiKhoan, MaVuAn), chỉ lọc lượt DangChoi.
    /// </summary>
    private static async Task TuChoiLuotDangChoiThuHaiAsync(CsdlSqlServer csdl)
    {
        await using var db = csdl.CreateDbContext();
        var dang = db.LuotChois.First(l => l.TrangThai == TrangThaiLuotChoi.DangChoi);
        db.LuotChois.Add(new LuotChoi { MaTaiKhoan = dang.MaTaiKhoan, MaVuAn = dang.MaVuAn });

        var loi = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Equal(2601, Assert.IsType<SqlException>(loi.InnerException).Number);   // trùng khóa của chỉ mục duy nhất
        // Chỉ mục sai cũng từ chối được lượt trên (thiếu bộ lọc thì chặn cả lượt mới sau khi đã kết thúc vụ án, thiếu
        // MaVuAn thì không chơi được hai vụ cùng lúc), nên soát thêm cột khóa và bộ lọc.
        Assert.Equal(new[] { "MaTaiKhoan ([TrangThai]='DangChoi')", "MaVuAn ([TrangThai]='DangChoi')" },
            await db.Database.SqlQueryRaw<string>("""
                SELECT CONCAT(COL_NAME(c.object_id, c.column_id), ' ', i.filter_definition) AS [Value]
                FROM sys.indexes i JOIN sys.index_columns c ON c.object_id = i.object_id AND c.index_id = i.index_id
                WHERE i.object_id = OBJECT_ID(N'LuotChoi') AND i.name = N'UX_LuotChoi_DangChoi' AND i.is_unique = 1
                ORDER BY c.key_ordinal
                """).ToListAsync());
    }

    [FactSqlServer]
    public async Task Migration_LuotDangChoiDuyNhat_DongLuotTrungCuRoiTaoChiMuc()
    {
        await using var csdl = new CsdlSqlServer();
        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);
        await using (var db = csdl.CreateDbContext())
        {
            var ma = db.TaiKhoans.Single(t => t.TenDangNhap == "nguoichoi").MaTaiKhoan;
            var bienKich = db.TaiKhoans.Single(t => t.TenDangNhap == "bienkich").MaTaiKhoan;
            var maVuAn = db.VuAns.Single().MaVuAn;
            var vuKhac = new VuAn { TenVuAn = "Vụ khác", MaNguoiTao = bienKich };
            db.VuAns.Add(vuKhac);
            await db.SaveChangesAsync();
            var moc = new DateTime(2026, 12, 1, 8, 0, 0);
            // Như CSDL có từ trước migration này (chưa có chỉ mục), nơi hai thẻ đã tạo hai lượt DangChoi cùng vụ án,
            // kèm các lượt mà bước lọc trùng không được đụng tới: lượt đã thắng của cặp đó, lượt đang chơi của tài
            // khoản khác và của vụ án khác. Đích chọn theo tên (migration thêm sau cũng bị gỡ theo). Ghi lượt bằng SQL:
            // lược đồ cũ có thể thiếu cột mà mô hình EF hiện tại có.
            var ds = db.Database.GetMigrations().ToList();
            var truoc = ds[ds.FindIndex(m => m.EndsWith("_LuotDangChoiDuyNhat", StringComparison.Ordinal)) - 1];
            await db.GetService<IMigrator>().MigrateAsync(truoc);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO LuotChoi (MaTaiKhoan, MaVuAn, BatDau)
                VALUES ({ma}, {maVuAn}, {moc}), ({ma}, {maVuAn}, {moc.AddMinutes(5)}),
                       ({bienKich}, {maVuAn}, {moc.AddMinutes(-10)}), ({ma}, {vuKhac.MaVuAn}, {moc.AddMinutes(-20)});
                INSERT INTO LuotChoi (MaTaiKhoan, MaVuAn, BatDau, KetThuc, TrangThai, Diem)
                VALUES ({ma}, {maVuAn}, {moc.AddHours(-1)}, {moc.AddMinutes(-30)}, 'Thang', 500);
                """);
        }

        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);

        await using (var sau = csdl.CreateDbContext())
        {
            Assert.Equal(new[]
                {
                    (TrangThaiLuotChoi.Thang, true),       // lượt đã thắng (có điểm) của cùng cặp: giữ nguyên
                    (TrangThaiLuotChoi.DangChoi, false),   // vụ án khác
                    (TrangThaiLuotChoi.DangChoi, false),   // tài khoản khác
                    (TrangThaiLuotChoi.Bo, true),          // lượt trùng cũ hơn: Bỏ cuộc (không bị xóa, có giờ kết thúc)
                    (TrangThaiLuotChoi.DangChoi, false),   // lượt mới nhất vẫn chơi tiếp được
                },
                sau.LuotChois.OrderBy(l => l.BatDau).AsEnumerable().Select(l => (l.TrangThai, l.KetThuc is not null)));
        }
        await TuChoiLuotDangChoiThuHaiAsync(csdl);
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
        var auth = new AuthService(uowFactory, new PhienLamViec(), new GioiHanDangNhap(), new GioiHanDoiEmail());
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

    [FactSqlServer]
    public async Task DuyetBanNhap_TheKhacDangTuChoiChuaXacNhan_ChoRoiKhongTaoVuAn()
    {
        await using var csdl = new CsdlSqlServer();
        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);
        var uowFactory = new UnitOfWorkFactory(csdl);
        var phien = new PhienLamViec();
        int ma;
        await using (var db = csdl.CreateDbContext())
        {
            var bienKich = db.TaiKhoans.Single(t => t.TenDangNhap == "bienkich");
            phien.DatNguoiDung(new TaiKhoanDTO { MaTaiKhoan = bienKich.MaTaiKhoan, TenVaiTro = VaiTroTen.BienKich });
            var banNhap = new BanNhapVuAn
            {
                MaNguoiYeuCau = bienKich.MaTaiKhoan,
                NoiDungJson = JsonVuAnNhap.GhiJson(VuAnNhapMau.HopLe()),
            };
            db.BanNhapVuAns.Add(banNhap);
            await db.SaveChangesAsync();
            ma = banNhap.MaBanNhap;
        }
        var draft = new DraftService(uowFactory, phien, new CaseValidator(), new BienKichAgentGia(),
            new NhatKyAgentService(uowFactory), new GioiHanYeuCauAI());

        // Thẻ khác đang từ chối bản nháp, chưa xác nhận giao dịch.
        await using var giu = csdl.CreateDbContext();
        await KiemTraBatRcsiAsync(giu);
        await using var gd = await giu.Database.BeginTransactionAsync();
        await giu.BanNhapVuAns.Where(b => b.MaBanNhap == ma)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.TrangThai, TrangThaiBanNhap.TuChoi));

        var duyet = draft.DuyetAsync(ma);
        await ChoBiChanAsync(giu, duyet);
        await gd.CommitAsync();

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => duyet);
        Assert.Equal(DraftService.BanNhapVuaDoi, loi.Message);
        await using var sau = csdl.CreateDbContext();
        var banNhapSau = sau.BanNhapVuAns.Single();
        Assert.Equal((1, TrangThaiBanNhap.TuChoi, (int?)null),
            (sau.VuAns.Count(), banNhapSau.TrangThai, banNhapSau.MaVuAnTao));
    }

    [FactSqlServer]
    public async Task KhoaQuanTri_NguoiBamDangBiKhoaChuaXacNhan_ChoRoiTuChoiNguoiBam()
    {
        await using var csdl = new CsdlSqlServer();
        await HoSoMatDbInitializer.KhoiTaoAsync(csdl);
        int maQuanTri, maQuanTri2;
        string dauPhien2;
        await using (var db = csdl.CreateDbContext())
        {
            var quanTri = db.TaiKhoans.Single(t => t.TenDangNhap == "quantri");
            var quanTri2 = new TaiKhoan
            {
                TenDangNhap = "quantri2",
                MatKhauHash = quanTri.MatKhauHash,
                HoTen = "Quản trị 2",
                MaVaiTro = quanTri.MaVaiTro,
            };
            db.TaiKhoans.Add(quanTri2);
            await db.SaveChangesAsync();
            (maQuanTri, maQuanTri2) = (quanTri.MaTaiKhoan, quanTri2.MaTaiKhoan);
            dauPhien2 = AuthService.TinhDauPhien(quanTri2);
        }
        // Phiên còn sống của quantri2 khóa quantri, đúng lúc quantri đang khóa quantri2 mà chưa xác nhận.
        var phien = new PhienLamViec();
        phien.DatNguoiDung(new TaiKhoanDTO
        {
            MaTaiKhoan = maQuanTri2, TenVaiTro = VaiTroTen.QuanTri, DauPhien = dauPhien2
        });
        var admin = new AdminService(new UnitOfWorkFactory(csdl), phien, new KiemTraKetNoiGia(), new GioiHanDangNhap());
        await using var giu = csdl.CreateDbContext();
        await KiemTraBatRcsiAsync(giu);
        await using var gd = await giu.Database.BeginTransactionAsync();
        await giu.TaiKhoans.Where(t => t.MaTaiKhoan == maQuanTri2)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.TrangThai, false));

        var khoa = admin.KhoaTaiKhoanAsync(maQuanTri);
        await ChoBiChanAsync(giu, khoa);
        await gd.CommitAsync();

        // Chờ xong mới đọc lại người bấm: quantri2 đã bị khóa nên bị từ chối, quantri vẫn hoạt động.
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => khoa);
        await using var sau = csdl.CreateDbContext();
        Assert.Equal((true, false), (sau.TaiKhoans.Single(t => t.MaTaiKhoan == maQuanTri).TrangThai,
            sau.TaiKhoans.Single(t => t.MaTaiKhoan == maQuanTri2).TrangThai));
    }

    /// <summary>
    /// CSDL do EF tạo bật READ_COMMITTED_SNAPSHOT: SELECT đọc bản đã xác nhận, không chờ giao dịch đang ghi, chỉ UPDATE
    /// chờ khóa dòng. Các test chờ khóa cần chế độ này để tái hiện cuộc đua giữa hai thẻ.
    /// </summary>
    private static async Task KiemTraBatRcsiAsync(HoSoMatDbContext db)
    {
        var batRcsi = await db.Database.SqlQuery<bool>(
            $"SELECT is_read_committed_snapshot_on AS [Value] FROM sys.databases WHERE name = DB_NAME()").SingleAsync();
        Assert.True(batRcsi, "CSDL do EF tạo phải bật READ_COMMITTED_SNAPSHOT");
    }

    /// <summary>
    /// Chờ tới khi <paramref name="viec"/> bị chặn bởi giao dịch đang mở của <paramref name="giu"/>, tức thao tác đã
    /// đọc xong và đang chờ khóa dòng để ghi. Thiếu quyền VIEW SERVER STATE thì sys.dm_exec_requests chỉ trả về phiên
    /// hiện tại mà không báo lỗi, nên kiểm quyền trước để không báo nhầm là thao tác không chờ.
    /// </summary>
    private static async Task ChoBiChanAsync(HoSoMatDbContext giu, Task viec)
    {
        Assert.True(await giu.Database.SqlQuery<int>(
                $"SELECT HAS_PERMS_BY_NAME(NULL, NULL, 'VIEW SERVER STATE') AS [Value]").SingleAsync() == 1,
            "Tài khoản HOSOMAT_SQLSERVER cần quyền VIEW SERVER STATE để thấy thao tác bị chặn.");
        for (var lan = 0; lan < 200 && !viec.IsCompleted; lan++)
        {
            if (await giu.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS [Value] FROM sys.dm_exec_requests WHERE blocking_session_id = @@SPID")
                    .SingleAsync() > 0)
                return;
            await Task.Delay(50);
        }
        if (viec.IsCompleted)
            await viec; // lỗi xảy ra sớm: hiện đúng nguyên nhân
        Assert.Fail("Thao tác không chờ khóa dòng mà giao dịch đang mở giữ.");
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
