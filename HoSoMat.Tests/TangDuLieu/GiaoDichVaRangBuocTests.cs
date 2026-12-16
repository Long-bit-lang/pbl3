using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.Tests.TangDuLieu;

public sealed class GiaoDichVaRangBuocTests : IDisposable
{
    private readonly CsdlKiemThu _csdl = CsdlKiemThu.CoDuLieuMau();
    private static MaMau Ma => CsdlKiemThu.Ma;

    public void Dispose() => _csdl.Dispose();

    private bool CoVaiTro(string ten) => _csdl.Doc(db => db.VaiTros.Any(v => v.TenVaiTro == ten));

    private static VaiTro VaiTroThu(string ten) => new() { TenVaiTro = ten };

    // ---------- UnitOfWork & giao dịch ----------

    [Fact]
    public async Task UnitOfWork_KhongSaveChanges_KhongGhi()
    {
        await using (var uow = _csdl.UowFactory.Tao())
            uow.Them(VaiTroThu("Tam"));

        Assert.False(CoVaiTro("Tam"));
    }

    [Fact]
    public async Task GiaoDich_KhongXacNhan_TuHoanTac()
    {
        await using (var uow = _csdl.UowFactory.Tao())
        {
            await using var giaoDich = await uow.BatDauGiaoDichAsync();
            uow.Them(VaiTroThu("Tam"));
            await uow.SaveChangesAsync();
        }

        Assert.False(CoVaiTro("Tam"));
    }

    [Fact]
    public async Task GiaoDich_XacNhan_GhiDuLieu()
    {
        await using (var uow = _csdl.UowFactory.Tao())
        {
            await using var giaoDich = await uow.BatDauGiaoDichAsync();
            uow.Them(VaiTroThu("Tam"));
            await uow.SaveChangesAsync();
            await giaoDich.XacNhanAsync();
        }

        Assert.True(CoVaiTro("Tam"));
    }

    [Fact]
    public async Task GiaoDich_Long_GiaoDichNgoaiQuyetDinh()
    {
        await using (var uow = _csdl.UowFactory.Tao())
        {
            await using var ngoai = await uow.BatDauGiaoDichAsync();
            await using (var trong = await uow.BatDauGiaoDichAsync())
            {
                uow.Them(VaiTroThu("Tam"));
                await uow.SaveChangesAsync();
                await trong.XacNhanAsync();
            }
            await ngoai.HoanTacAsync();
            await ngoai.XacNhanAsync();   // đã kết thúc: không làm gì, không lỗi
        }

        Assert.False(CoVaiTro("Tam"));
    }

    // ---------- Ràng buộc ----------

    [Theory]
    [InlineData("UPDATE VuAn SET DoKho = 6")]
    [InlineData("UPDATE VuAn SET TrangThai = 'Khac'")]
    [InlineData("UPDATE ManhMoi SET Loai = 'Khac'")]
    [InlineData("UPDATE ManhMoi SET MaDiaDiem = NULL, MaNhanVatNguon = NULL")]
    [InlineData("UPDATE BiMat SET MucDo = 4")]
    [InlineData("UPDATE CauHinhAI SET ThoiGianChoGiay = 4")]
    [InlineData("UPDATE CauHinhAI SET NhaCungCap = 'Khac'")]
    [InlineData("UPDATE CauHinhAI SET LoaiAgent = 'NPC'")]
    [InlineData("UPDATE VaiTro SET TenVaiTro = 'QuanTri'")]
    [InlineData("DELETE FROM NhanVat WHERE HoTen = 'Phạm Văn Lộc'")]
    public void RangBuoc_CheckUniqueKhoaNgoai_TuChoiDuLieuSai(string sql)
    {
        var loi = Assert.Throws<SqliteException>(() => _csdl.ChayLenh(sql));

        Assert.Equal(19, loi.SqliteErrorCode);   // SQLITE_CONSTRAINT
    }

    [Fact]
    public void RangBuoc_TenDangNhapTrung_BiTuChoi()
        => Assert.Throws<DbUpdateException>(() => _csdl.ThemTaiKhoan("nguoichoi"));

    [Fact]
    public void RangBuoc_Email_NhieuNullDuocPhep_TrungGiaTriBiTuChoi()
    {
        _csdl.ThemTaiKhoan("khong_email_1");
        _csdl.ThemTaiKhoan("khong_email_2");
        _csdl.ThemTaiKhoan("co_email_1", email: "x@y.vn");

        Assert.Throws<DbUpdateException>(() => _csdl.ThemTaiKhoan("co_email_2", email: "x@y.vn"));
    }

    [Fact]
    public void RangBuoc_LuotChoi_ManhMoiTrung_HaiKetLuan_ThaiDoNgoaiKhoang()
    {
        var maLuot = _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn);
        _csdl.ThemManhMoiDaThu(maLuot, Ma.M1);
        KetLuan KetLuanMoi(byte? diem) => new()
        {
            MaLuotChoi = maLuot,
            MaNhanVatBiBuocToi = Ma.Loc,
            LapLuan = "x",
            DiemLapLuan = diem
        };

        Assert.Throws<DbUpdateException>(() => _csdl.ThemManhMoiDaThu(maLuot, Ma.M1));
        Assert.Throws<DbUpdateException>(() => _csdl.Sua(db => db.KetLuans.Add(KetLuanMoi(101))));
        _csdl.Sua(db => db.KetLuans.Add(KetLuanMoi(100)));
        Assert.Throws<DbUpdateException>(() => _csdl.Sua(db => db.KetLuans.Add(KetLuanMoi(1))));
        Assert.Throws<DbUpdateException>(() => _csdl.Sua(db => db.ThaiDoNPCs.Add(
            new ThaiDoNPC { MaLuotChoi = maLuot, MaNhanVat = Ma.Loc, DoTinTuong = 101 })));
        Assert.Throws<DbUpdateException>(() => _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, "Khac"));
    }

    [Fact]
    public void RangBuoc_LuotChoi_MotLuotDangChoiMoiTaiKhoanVaVuAn()
    {
        _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn);
        // Lượt đã kết thúc và lượt của tài khoản khác vẫn thêm được: chỉ mục có lọc chứ không phải UNIQUE thường.
        _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Bo);
        _csdl.ThemLuotChoi(Ma.BienKich, Ma.VuAn);

        Assert.Throws<DbUpdateException>(() => _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn));
    }
}
